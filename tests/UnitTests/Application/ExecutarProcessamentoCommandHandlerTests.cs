using System.Net;
using Application;
using Application.Abstractions.Media;
using Application.Abstractions.Messaging;
using Application.Abstractions.Persistence;
using Application.Abstractions.Storage;
using Application.Options;
using Application.UseCases.Processamento.Commands.ExecutarProcessamento;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace UnitTests.Application;

public sealed class ExecutarProcessamentoCommandHandlerTests
{
    [Fact]
    public async Task Handle_FluxoFeliz_PublicaIniciadoCriandoZipESucesso()
    {
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(
            Guid.NewGuid(), Guid.NewGuid(), 30, "https://signed.read", agora, 60, 1_048_576);
        entity.TentarClaimLease("worker-a", agora, agora.AddMinutes(5));

        var outboxMessages = new List<OutboxMessage>();
        var repo = new Mock<IProcessamentoRepository>();
        SetupLeaseRenewal(repo, true);
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);
        SetupStatusFromEntity(repo, entity);

        var outbox = new Mock<IOutboxRepository>();
        outbox.Setup(o => o.AddAsync(It.IsAny<OutboxMessage>(), It.IsAny<CancellationToken>()))
            .Callback<OutboxMessage, CancellationToken>((m, _) => outboxMessages.Add(m))
            .Returns(Task.CompletedTask);

        var factory = new Mock<IProcessamentoEventFactory>();
        factory.Setup(f => f.Iniciado(It.IsAny<Processamento>(), It.IsAny<DateTimeOffset>()))
            .Returns((Processamento _, DateTimeOffset at) =>
                OutboxMessage.Create(Guid.NewGuid(), "processamento-video-atualizado", 1, at, "{\"status\":\"iniciado\"}"));
        factory.Setup(f => f.CriandoZip(It.IsAny<Processamento>(), It.IsAny<DateTimeOffset>()))
            .Returns((Processamento _, DateTimeOffset at) =>
                OutboxMessage.Create(Guid.NewGuid(), "processamento-video-atualizado", 1, at, "{\"status\":\"criandoZip\"}"));
        factory.Setup(f => f.Sucesso(It.IsAny<Processamento>(), It.IsAny<DateTimeOffset>()))
            .Returns((Processamento _, DateTimeOffset at) =>
                OutboxMessage.Create(Guid.NewGuid(), "processamento-video-atualizado", 1, at, "{\"status\":\"sucesso\"}"));

        var storage = new Mock<IObjectStorage>();
        storage.Setup(s => s.ExistsAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        storage.Setup(s => s.UploadAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<Stream>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        storage.Setup(s => s.OpenReadAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new MemoryStream([0xFF, 0xD8, 0xFF, 0xD9]));
        storage.Setup(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var downloader = new Mock<IOriginalDownloader>();
        downloader.Setup(d => d.DownloadToFileAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var extractor = new FakeFrameExtractor(entity.TotalFrames);

        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var logger = new ScopeCapturingLogger<ExecutarProcessamentoCommandHandler>();
        var handler = CreateHandler(
            repo.Object,
            outbox.Object,
            uow.Object,
            storage.Object,
            downloader.Object,
            extractor,
            factory.Object,
            maxAttempts: 5,
            logger: logger);

        await handler.Handle(new ExecutarProcessamentoCommand(entity.VideoId), CancellationToken.None);

        Assert.Equal(StatusProcessamento.Sucesso, entity.Status);
        Assert.Null(entity.SignedReadUrl);
        Assert.Equal(3, outboxMessages.Count);
        var extraindo = Assert.Single(
            logger.Scopes,
            scope => Equals(scope["eventName"], "processamento.fase.extraindo_frames"));
        Assert.Equal(entity.VideoId, extraindo["videoId"]);
        Assert.True(Assert.IsType<double>(extraindo["duracaoSegundos"]) >= 0);
        Assert.IsType<double>(extraindo["razaoPorDuracaoVideo"]);
        Assert.IsType<double>(extraindo["segundosPorMb"]);
        var criandoZip = Assert.Single(
            logger.Scopes,
            scope => Equals(scope["eventName"], "processamento.fase.criando_zip"));
        Assert.Equal(entity.VideoId, criandoZip["videoId"]);
        Assert.True(Assert.IsType<double>(criandoZip["duracaoSegundos"]) >= 0);
        Assert.IsType<double>(criandoZip["razaoPorDuracaoVideo"]);
        Assert.IsType<double>(criandoZip["segundosPorMb"]);
        var sucesso = Assert.Single(
            logger.Scopes,
            scope => Equals(scope["eventName"], "processamento.job.sucesso"));
        Assert.Equal(entity.VideoId, sucesso["videoId"]);
        var duracao = Assert.IsType<double>(sucesso["duracaoSegundos"]);
        Assert.True(duracao >= 0);
        Assert.IsType<double>(sucesso["razaoPorDuracaoVideo"]);
        Assert.IsType<double>(sucesso["segundosPorMb"]);
        storage.Verify(
            s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.AtLeastOnce);
    }

    [Fact]
    public async Task Handle_Retomada_DescartaFramesJaConfirmadosEContinuaDoProximo()
    {
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(
            Guid.NewGuid(), Guid.NewGuid(), 120, "https://signed.read", agora, 60, 1_048_576);
        entity.TentarClaimLease("worker-a", agora, agora.AddMinutes(5));
        entity.ConfirmarFrameFonte(0, agora);
        entity.ConfirmarFrameFonte(30, agora);

        var uploads = new List<string>();
        var (handler, extractor) = CreateHappyPath(entity, uploads);

        await handler.Handle(new ExecutarProcessamentoCommand(entity.VideoId), CancellationToken.None);

        Assert.Equal(StatusProcessamento.Sucesso, entity.Status);
        Assert.Equal([0, 30, 60, 90], extractor.Emitted);
        Assert.Equal(
            [entity.FrameObjectKey(60), entity.FrameObjectKey(90), entity.ZipObjectKey],
            uploads);
    }

    [Fact]
    public async Task Handle_ExtracaoCompleta_EncerraEnumeracaoDoExtrator()
    {
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(
            Guid.NewGuid(), Guid.NewGuid(), 60, "https://signed.read", agora, 60, 1_048_576);
        entity.TentarClaimLease("worker-a", agora, agora.AddMinutes(5));
        var (handler, extractor) = CreateHappyPath(entity, [], extractorTotalFrames: 3000);

        await handler.Handle(new ExecutarProcessamentoCommand(entity.VideoId), CancellationToken.None);

        Assert.Equal(StatusProcessamento.Sucesso, entity.Status);
        Assert.Equal([0, 30], extractor.Emitted);
        Assert.True(extractor.Encerrado);
    }

    [Fact]
    public async Task Handle_ExtratorTerminaAntesDoPrevisto_RegistraTentativaComFalha()
    {
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(
            Guid.NewGuid(), Guid.NewGuid(), 300, "https://signed.read", agora, 60, 1_048_576);
        entity.TentarClaimLease("worker-a", agora, agora.AddMinutes(5));
        var (handler, _) = CreateHappyPath(entity, [], extractorTotalFrames: 60);

        await handler.Handle(new ExecutarProcessamentoCommand(entity.VideoId), CancellationToken.None);

        Assert.NotEqual(StatusProcessamento.Sucesso, entity.Status);
        Assert.Equal(1, entity.Tentativas);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public async Task Handle_CancelamentoNoMeioDoStream_PublicaCanceladoEEncerraExtrator(int chamadaDoCancelamento)
    {
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(
            Guid.NewGuid(), Guid.NewGuid(), 120, "https://signed.read", agora, 60, 1_048_576);
        entity.TentarClaimLease("worker-a", agora, agora.AddMinutes(5));
        var (handler, extractor) = CreateHappyPath(entity, [], cancelarNaChamada: chamadaDoCancelamento);

        await handler.Handle(new ExecutarProcessamentoCommand(entity.VideoId), CancellationToken.None);

        Assert.Equal(StatusProcessamento.Cancelado, entity.Status);
        Assert.True(extractor.Encerrado);
    }

    [Fact]
    public async Task Handle_LeasePerdidoNoMeioDoStream_EncerraSemConcluir()
    {
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(
            Guid.NewGuid(), Guid.NewGuid(), 120, "https://signed.read", agora, 60, 1_048_576);
        entity.TentarClaimLease("worker-a", agora, agora.AddMinutes(5));
        var (handler, extractor) = CreateHappyPath(entity, [], perderLeaseNaRenovacao: 2);

        await handler.Handle(new ExecutarProcessamentoCommand(entity.VideoId), CancellationToken.None);

        Assert.NotEqual(StatusProcessamento.Sucesso, entity.Status);
        Assert.Equal(0, entity.UltimoFrameProcessado);
        Assert.True(extractor.Encerrado);
    }

    [Fact]
    public async Task Handle_ExtratorEntregaFrameForaDeOrdem_RegistraTentativaComFalha()
    {
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(
            Guid.NewGuid(), Guid.NewGuid(), 120, "https://signed.read", agora, 60, 1_048_576);
        entity.TentarClaimLease("worker-a", agora, agora.AddMinutes(5));
        var (handler, _) = CreateHappyPath(entity, [], sequencia: [0, 60, 90]);

        await handler.Handle(new ExecutarProcessamentoCommand(entity.VideoId), CancellationToken.None);

        Assert.NotEqual(StatusProcessamento.Sucesso, entity.Status);
        Assert.Equal(1, entity.Tentativas);
        Assert.Equal(0, entity.UltimoFrameProcessado);
    }

    private static (ExecutarProcessamentoCommandHandler Handler, FakeFrameExtractor Extractor) CreateHappyPath(
        Processamento entity,
        List<string> uploads,
        int? extractorTotalFrames = null,
        int? cancelarNaChamada = null,
        int? perderLeaseNaRenovacao = null,
        IReadOnlyList<int>? sequencia = null)
    {
        var repo = new Mock<IProcessamentoRepository>();
        var renovacoes = 0;
        repo.Setup(r => r.RenovarLeaseAsync(
                It.IsAny<Guid>(),
                It.IsAny<string>(),
                It.IsAny<DateTimeOffset>(),
                It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => ++renovacoes != perderLeaseNaRenovacao);
        repo.Setup(r => r.GetDonoDoLeaseAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("worker-a");
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);
        var chamadas = 0;
        repo.Setup(r => r.GetStatusAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => ++chamadas >= cancelarNaChamada
                ? StatusProcessamento.CancelamentoSolicitado
                : entity.Status);
        SetupConditionalStatusUpdates(repo, entity);

        var outbox = new Mock<IOutboxRepository>();
        outbox.Setup(o => o.AddAsync(It.IsAny<OutboxMessage>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var factory = new Mock<IProcessamentoEventFactory>();
        factory.Setup(f => f.Iniciado(It.IsAny<Processamento>(), It.IsAny<DateTimeOffset>()))
            .Returns((Processamento _, DateTimeOffset at) =>
                OutboxMessage.Create(Guid.NewGuid(), "processamento-video-atualizado", 1, at, "{\"status\":\"iniciado\"}"));
        factory.Setup(f => f.CriandoZip(It.IsAny<Processamento>(), It.IsAny<DateTimeOffset>()))
            .Returns((Processamento _, DateTimeOffset at) =>
                OutboxMessage.Create(Guid.NewGuid(), "processamento-video-atualizado", 1, at, "{\"status\":\"criandoZip\"}"));
        factory.Setup(f => f.Sucesso(It.IsAny<Processamento>(), It.IsAny<DateTimeOffset>()))
            .Returns((Processamento _, DateTimeOffset at) =>
                OutboxMessage.Create(Guid.NewGuid(), "processamento-video-atualizado", 1, at, "{\"status\":\"sucesso\"}"));

        factory.Setup(f => f.Cancelado(It.IsAny<Processamento>(), It.IsAny<DateTimeOffset>()))
            .Returns((Processamento _, DateTimeOffset at) =>
                OutboxMessage.Create(Guid.NewGuid(), "processamento-video-atualizado", 1, at, "{\"status\":\"cancelado\"}"));
        factory.Setup(f => f.Falha(It.IsAny<Processamento>(), It.IsAny<string>(), It.IsAny<DateTimeOffset>()))
            .Returns((Processamento _, string _, DateTimeOffset at) =>
                OutboxMessage.Create(Guid.NewGuid(), "processamento-video-atualizado", 1, at, "{\"status\":\"falha\"}"));

        var storage = new Mock<IObjectStorage>();
        storage.Setup(s => s.ExistsAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        storage.Setup(s => s.UploadAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<Stream>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, string, Stream, string, CancellationToken>((_, key, _, _, _) => uploads.Add(key))
            .Returns(Task.CompletedTask);
        storage.Setup(s => s.OpenReadAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new MemoryStream([0xFF, 0xD8, 0xFF, 0xD9]));
        storage.Setup(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var downloader = new Mock<IOriginalDownloader>();
        downloader.Setup(d => d.DownloadToFileAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var extractor = new FakeFrameExtractor(extractorTotalFrames ?? entity.TotalFrames, sequencia);
        var handler = CreateHandler(
            repo.Object,
            outbox.Object,
            uow.Object,
            storage.Object,
            downloader.Object,
            extractor,
            factory.Object);
        return (handler, extractor);
    }

    [Fact]
    public async Task Handle_CancelamentoDuranteConclusao_NaoPublicaSucesso()
    {
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(
            Guid.NewGuid(), Guid.NewGuid(), 30, "https://signed.read", agora, 60, 1_048_576);
        entity.TentarClaimLease("worker-a", agora, agora.AddMinutes(5));

        var repo = new Mock<IProcessamentoRepository>();
        SetupLeaseRenewal(repo, true);
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);
        repo.Setup(r => r.GetStatusAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => entity.Status is StatusProcessamento.CriandoZip
                ? StatusProcessamento.CancelamentoSolicitado
                : entity.Status);
        SetupConditionalStatusUpdates(repo, entity);
        repo.Setup(r => r.TryMarcarSucessoSeCriandoZipAsync(
                entity.VideoId,
                It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        OutboxMessage? cancelado = null;
        var outbox = new Mock<IOutboxRepository>();
        outbox.Setup(o => o.AddAsync(It.IsAny<OutboxMessage>(), It.IsAny<CancellationToken>()))
            .Callback<OutboxMessage, CancellationToken>((m, _) =>
            {
                if (m.Payload.Contains("cancelado", StringComparison.Ordinal))
                {
                    cancelado = m;
                }
            })
            .Returns(Task.CompletedTask);

        var factory = new Mock<IProcessamentoEventFactory>();
        factory.Setup(f => f.Iniciado(It.IsAny<Processamento>(), It.IsAny<DateTimeOffset>()))
            .Returns((Processamento _, DateTimeOffset at) =>
                OutboxMessage.Create(Guid.NewGuid(), "processamento-video-atualizado", 1, at, "{\"status\":\"iniciado\"}"));
        factory.Setup(f => f.CriandoZip(It.IsAny<Processamento>(), It.IsAny<DateTimeOffset>()))
            .Returns((Processamento _, DateTimeOffset at) =>
                OutboxMessage.Create(Guid.NewGuid(), "processamento-video-atualizado", 1, at, "{\"status\":\"criandoZip\"}"));
        factory.Setup(f => f.Cancelado(It.IsAny<Processamento>(), It.IsAny<DateTimeOffset>()))
            .Returns((Processamento _, DateTimeOffset at) =>
                OutboxMessage.Create(Guid.NewGuid(), "processamento-video-atualizado", 1, at, "{\"status\":\"cancelado\"}"));

        var storage = new Mock<IObjectStorage>();
        storage.Setup(s => s.ExistsAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        storage.Setup(s => s.UploadAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<Stream>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        storage.Setup(s => s.OpenReadAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new MemoryStream([0xFF, 0xD8, 0xFF, 0xD9]));
        storage.Setup(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var downloader = new Mock<IOriginalDownloader>();
        downloader.Setup(d => d.DownloadToFileAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var handler = CreateHandler(
            repo.Object,
            outbox.Object,
            uow.Object,
            storage.Object,
            downloader.Object,
            new FakeFrameExtractor(entity.TotalFrames),
            factory.Object);

        await handler.Handle(new ExecutarProcessamentoCommand(entity.VideoId), CancellationToken.None);

        Assert.Equal(StatusProcessamento.Cancelado, entity.Status);
        Assert.NotNull(cancelado);
        factory.Verify(
            f => f.Sucesso(It.IsAny<Processamento>(), It.IsAny<DateTimeOffset>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_CancelamentoSolicitado_PublicaCancelado()
    {
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 100, "https://signed.read", agora);
        entity.SolicitarCancelamento(agora);

        OutboxMessage? captured = null;
        var repo = new Mock<IProcessamentoRepository>();
        SetupLeaseRenewal(repo, true);
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);
        SetupStatusFromEntity(repo, entity);

        var outbox = new Mock<IOutboxRepository>();
        outbox.Setup(o => o.AddAsync(It.IsAny<OutboxMessage>(), It.IsAny<CancellationToken>()))
            .Callback<OutboxMessage, CancellationToken>((m, _) => captured = m)
            .Returns(Task.CompletedTask);

        var factory = new Mock<IProcessamentoEventFactory>();
        factory.Setup(f => f.Cancelado(entity, It.IsAny<DateTimeOffset>()))
            .Returns((Processamento _, DateTimeOffset at) =>
                OutboxMessage.Create(Guid.NewGuid(), "processamento-video-atualizado", 1, at, "{\"status\":\"cancelado\"}"));

        var storage = new Mock<IObjectStorage>();
        storage.Setup(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var handler = CreateHandler(
            repo.Object,
            outbox.Object,
            Mock.Of<IUnitOfWork>(),
            storage.Object,
            Mock.Of<IOriginalDownloader>(),
            Mock.Of<IFrameExtractor>(),
            factory.Object);

        await handler.Handle(new ExecutarProcessamentoCommand(entity.VideoId), CancellationToken.None);

        Assert.Equal(StatusProcessamento.Cancelado, entity.Status);
        Assert.Null(entity.SignedReadUrl);
        Assert.NotNull(captured);
    }

    [Fact]
    public async Task Handle_CancelamentoNoBancoDuranteExtracao_PublicaCancelado()
    {
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 300, "https://signed.read", agora);
        entity.TentarClaimLease("worker-a", agora, agora.AddMinutes(5));

        OutboxMessage? captured = null;
        var repo = new Mock<IProcessamentoRepository>();
        SetupLeaseRenewal(repo, true);
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);
        repo.Setup(r => r.GetStatusAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(StatusProcessamento.CancelamentoSolicitado);
        SetupConditionalStatusUpdates(repo, entity);

        var outbox = new Mock<IOutboxRepository>();
        outbox.Setup(o => o.AddAsync(It.IsAny<OutboxMessage>(), It.IsAny<CancellationToken>()))
            .Callback<OutboxMessage, CancellationToken>((m, _) => captured = m)
            .Returns(Task.CompletedTask);

        var factory = new Mock<IProcessamentoEventFactory>();
        factory.Setup(f => f.Cancelado(It.IsAny<Processamento>(), It.IsAny<DateTimeOffset>()))
            .Returns((Processamento _, DateTimeOffset at) =>
                OutboxMessage.Create(Guid.NewGuid(), "processamento-video-atualizado", 1, at, "{\"status\":\"cancelado\"}"));

        var storage = new Mock<IObjectStorage>();
        storage.Setup(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var downloader = new Mock<IOriginalDownloader>();
        downloader.Setup(d => d.DownloadToFileAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var handler = CreateHandler(
            repo.Object,
            outbox.Object,
            Mock.Of<IUnitOfWork>(),
            storage.Object,
            downloader.Object,
            Mock.Of<IFrameExtractor>(),
            factory.Object);

        await handler.Handle(new ExecutarProcessamentoCommand(entity.VideoId), CancellationToken.None);

        Assert.Equal(StatusProcessamento.Cancelado, entity.Status);
        Assert.Null(entity.SignedReadUrl);
        Assert.NotNull(captured);
    }

    [Fact]
    public async Task Handle_CanceladoNoBancoDuranteExtracao_AbortaSemRepublicar()
    {
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 300, "https://signed.read", agora);
        entity.TentarClaimLease("worker-a", agora, agora.AddMinutes(5));

        var repo = new Mock<IProcessamentoRepository>();
        SetupLeaseRenewal(repo, true);
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);
        repo.Setup(r => r.GetStatusAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(StatusProcessamento.Cancelado);

        var outbox = new Mock<IOutboxRepository>(MockBehavior.Strict);
        var downloader = new Mock<IOriginalDownloader>();
        downloader.Setup(d => d.DownloadToFileAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var handler = CreateHandler(
            repo.Object,
            outbox.Object,
            Mock.Of<IUnitOfWork>(),
            Mock.Of<IObjectStorage>(),
            downloader.Object,
            Mock.Of<IFrameExtractor>(),
            Mock.Of<IProcessamentoEventFactory>());

        await handler.Handle(new ExecutarProcessamentoCommand(entity.VideoId), CancellationToken.None);

        Assert.Equal(StatusProcessamento.Enfileirado, entity.Status);
        Assert.Equal("https://signed.read", entity.SignedReadUrl);
    }

    [Fact]
    public async Task Handle_CancelamentoAposExtrairFrame_PublicaCancelado()
    {
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 300, "https://signed.read", agora);
        entity.TentarClaimLease("worker-a", agora, agora.AddMinutes(5));

        var statusCalls = 0;
        OutboxMessage? captured = null;
        var repo = new Mock<IProcessamentoRepository>();
        SetupLeaseRenewal(repo, true);
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);
        repo.Setup(r => r.GetStatusAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                statusCalls++;
                return statusCalls == 1
                    ? StatusProcessamento.ExtraindoFrames
                    : StatusProcessamento.CancelamentoSolicitado;
            });
        SetupConditionalStatusUpdates(repo, entity);

        var outbox = new Mock<IOutboxRepository>();
        outbox.Setup(o => o.AddAsync(It.IsAny<OutboxMessage>(), It.IsAny<CancellationToken>()))
            .Callback<OutboxMessage, CancellationToken>((m, _) => captured = m)
            .Returns(Task.CompletedTask);

        var factory = new Mock<IProcessamentoEventFactory>();
        factory.Setup(f => f.Cancelado(It.IsAny<Processamento>(), It.IsAny<DateTimeOffset>()))
            .Returns((Processamento _, DateTimeOffset at) =>
                OutboxMessage.Create(Guid.NewGuid(), "processamento-video-atualizado", 1, at, "{\"status\":\"cancelado\"}"));

        var storage = new Mock<IObjectStorage>();
        storage.Setup(s => s.ExistsAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        storage.Setup(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var downloader = new Mock<IOriginalDownloader>();
        downloader.Setup(d => d.DownloadToFileAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var extractor = new FakeFrameExtractor(entity.TotalFrames);

        var handler = CreateHandler(
            repo.Object,
            outbox.Object,
            Mock.Of<IUnitOfWork>(),
            storage.Object,
            downloader.Object,
            extractor,
            factory.Object);

        await handler.Handle(new ExecutarProcessamentoCommand(entity.VideoId), CancellationToken.None);

        Assert.Equal(StatusProcessamento.Cancelado, entity.Status);
        Assert.Null(entity.SignedReadUrl);
        Assert.NotNull(captured);
        storage.Verify(
            s => s.UploadAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<Stream>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_CancelamentoAntesDoZip_PublicaCancelado()
    {
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 30, "https://signed.read", agora);
        entity.TentarClaimLease("worker-a", agora, agora.AddMinutes(5));

        var statusCalls = 0;
        OutboxMessage? captured = null;
        var repo = new Mock<IProcessamentoRepository>();
        SetupLeaseRenewal(repo, true);
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);
        repo.Setup(r => r.GetStatusAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                statusCalls++;
                return statusCalls <= 3
                    ? StatusProcessamento.ExtraindoFrames
                    : StatusProcessamento.CancelamentoSolicitado;
            });
        SetupConditionalStatusUpdates(repo, entity);

        var outbox = new Mock<IOutboxRepository>();
        outbox.Setup(o => o.AddAsync(It.IsAny<OutboxMessage>(), It.IsAny<CancellationToken>()))
            .Callback<OutboxMessage, CancellationToken>((m, _) => captured = m)
            .Returns(Task.CompletedTask);

        var factory = new Mock<IProcessamentoEventFactory>();
        factory.Setup(f => f.Iniciado(It.IsAny<Processamento>(), It.IsAny<DateTimeOffset>()))
            .Returns((Processamento _, DateTimeOffset at) =>
                OutboxMessage.Create(Guid.NewGuid(), "processamento-video-atualizado", 1, at, "{\"status\":\"iniciado\"}"));
        factory.Setup(f => f.CriandoZip(It.IsAny<Processamento>(), It.IsAny<DateTimeOffset>()))
            .Returns((Processamento _, DateTimeOffset at) =>
                OutboxMessage.Create(Guid.NewGuid(), "processamento-video-atualizado", 1, at, "{\"status\":\"criandoZip\"}"));
        factory.Setup(f => f.Cancelado(It.IsAny<Processamento>(), It.IsAny<DateTimeOffset>()))
            .Returns((Processamento _, DateTimeOffset at) =>
                OutboxMessage.Create(Guid.NewGuid(), "processamento-video-atualizado", 1, at, "{\"status\":\"cancelado\"}"));

        var storage = new Mock<IObjectStorage>();
        storage.Setup(s => s.ExistsAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        storage.Setup(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var downloader = new Mock<IOriginalDownloader>();
        downloader.Setup(d => d.DownloadToFileAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var handler = CreateHandler(
            repo.Object,
            outbox.Object,
            Mock.Of<IUnitOfWork>(),
            storage.Object,
            downloader.Object,
            new FakeFrameExtractor(entity.TotalFrames),
            factory.Object);

        await handler.Handle(new ExecutarProcessamentoCommand(entity.VideoId), CancellationToken.None);

        Assert.Equal(StatusProcessamento.Cancelado, entity.Status);
        Assert.Null(entity.SignedReadUrl);
        Assert.NotNull(captured);
        storage.Verify(
            s => s.OpenReadAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_UrlAusente_MarcaFalha()
    {
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 100, "https://signed.read", agora);
        entity.LimparSignedReadUrl(agora);

        OutboxMessage? captured = null;
        var repo = new Mock<IProcessamentoRepository>();
        SetupLeaseRenewal(repo, true);
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);
        SetupStatusFromEntity(repo, entity);

        var outbox = new Mock<IOutboxRepository>();
        outbox.Setup(o => o.AddAsync(It.IsAny<OutboxMessage>(), It.IsAny<CancellationToken>()))
            .Callback<OutboxMessage, CancellationToken>((m, _) => captured = m)
            .Returns(Task.CompletedTask);

        var factory = new Mock<IProcessamentoEventFactory>();
        factory.Setup(f => f.Falha(entity, It.IsAny<string>(), It.IsAny<DateTimeOffset>()))
            .Returns((Processamento _, string _, DateTimeOffset at) =>
                OutboxMessage.Create(Guid.NewGuid(), "processamento-video-atualizado", 1, at, "{}"));

        var handler = CreateHandler(
            repo.Object,
            outbox.Object,
            Mock.Of<IUnitOfWork>(),
            Mock.Of<IObjectStorage>(),
            Mock.Of<IOriginalDownloader>(),
            Mock.Of<IFrameExtractor>(),
            factory.Object);

        await handler.Handle(new ExecutarProcessamentoCommand(entity.VideoId), CancellationToken.None);

        Assert.Equal(StatusProcessamento.Falha, entity.Status);
        Assert.NotNull(captured);
    }

    [Fact]
    public async Task Handle_FalhaMasLeaseDeOutroWorker_NaoMexeNoJob()
    {
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 100, "https://signed.read", agora);
        entity.TentarClaimLease("worker-a", agora, agora.AddMinutes(5));

        var repo = new Mock<IProcessamentoRepository>();
        SetupLeaseRenewal(repo, true);
        repo.Setup(r => r.GetDonoDoLeaseAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync("worker-b");
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);
        SetupStatusFromEntity(repo, entity);

        var downloader = new Mock<IOriginalDownloader>();
        downloader.Setup(d => d.DownloadToFileAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new IOException("download failed"));

        var uow = new Mock<IUnitOfWork>(MockBehavior.Strict);
        var handler = CreateHandler(
            repo.Object,
            Mock.Of<IOutboxRepository>(MockBehavior.Strict),
            uow.Object,
            Mock.Of<IObjectStorage>(),
            downloader.Object,
            Mock.Of<IFrameExtractor>(),
            Mock.Of<IProcessamentoEventFactory>());

        await handler.Handle(new ExecutarProcessamentoCommand(entity.VideoId), CancellationToken.None);

        Assert.Equal(0, entity.Tentativas);
        Assert.Equal("worker-a", entity.DonoDoLease);
        Assert.NotEqual(StatusProcessamento.Falha, entity.Status);
    }

    [Fact]
    public async Task Handle_FalhaAtingeMaxAttempts_MarcaFalha()
    {
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 100, "https://signed.read", agora);
        entity.TentarClaimLease("worker-a", agora, agora.AddMinutes(5));
        entity.IncrementarTentativa(agora);
        entity.IncrementarTentativa(agora);

        var repo = new Mock<IProcessamentoRepository>();
        SetupLeaseRenewal(repo, true);
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);
        SetupStatusFromEntity(repo, entity);

        var outbox = new Mock<IOutboxRepository>();
        outbox.Setup(o => o.AddAsync(It.IsAny<OutboxMessage>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        string? motivoCapturado = null;
        var factory = new Mock<IProcessamentoEventFactory>();
        factory.Setup(f => f.Falha(It.IsAny<Processamento>(), It.IsAny<string>(), It.IsAny<DateTimeOffset>()))
            .Callback<Processamento, string, DateTimeOffset>((_, motivo, _) => motivoCapturado = motivo)
            .Returns((Processamento _, string _, DateTimeOffset at) =>
                OutboxMessage.Create(Guid.NewGuid(), "processamento-video-atualizado", 1, at, "{}"));

        var downloader = new Mock<IOriginalDownloader>();
        downloader.Setup(d => d.DownloadToFileAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException(
                "Response status code does not indicate success: 404 (Not Found).",
                null,
                HttpStatusCode.NotFound));

        var handler = CreateHandler(
            repo.Object,
            outbox.Object,
            Mock.Of<IUnitOfWork>(),
            Mock.Of<IObjectStorage>(),
            downloader.Object,
            Mock.Of<IFrameExtractor>(),
            factory.Object,
            maxAttempts: 3);

        await handler.Handle(new ExecutarProcessamentoCommand(entity.VideoId), CancellationToken.None);

        Assert.Equal(StatusProcessamento.Falha, entity.Status);
        Assert.Equal(3, entity.Tentativas);
        Assert.Equal(MotivoFalhaUsuario.OriginalIndisponivel, entity.MotivoFalha);
        Assert.Equal(MotivoFalhaUsuario.OriginalIndisponivel, motivoCapturado);
    }

    [Fact]
    public async Task Handle_LeasePerdidoNoInicio_NaoExtraiNemPublica()
    {
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 30, "https://signed.read", agora);
        entity.TentarClaimLease("worker-a", agora, agora.AddMinutes(5));

        var repo = new Mock<IProcessamentoRepository>();
        SetupLeaseRenewal(repo, false);
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);
        SetupStatusFromEntity(repo, entity);

        var outbox = new Mock<IOutboxRepository>(MockBehavior.Strict);
        var extractor = new Mock<IFrameExtractor>(MockBehavior.Strict);
        var logger = new ScopeCapturingLogger<ExecutarProcessamentoCommandHandler>();
        var handler = CreateHandler(
            repo.Object,
            outbox.Object,
            Mock.Of<IUnitOfWork>(),
            Mock.Of<IObjectStorage>(),
            Mock.Of<IOriginalDownloader>(),
            extractor.Object,
            Mock.Of<IProcessamentoEventFactory>(),
            logger: logger);

        await handler.Handle(new ExecutarProcessamentoCommand(entity.VideoId), CancellationToken.None);

        Assert.NotEqual(StatusProcessamento.Sucesso, entity.Status);
        Assert.Single(
            logger.Scopes,
            scope => Equals(scope["eventName"], "processamento.job.lease_perdido"));
    }

    [Fact]
    public async Task Handle_LeasePerdidoAntesDeConcluir_NaoPublicaSucesso()
    {
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 30, "https://signed.read", agora);
        entity.TentarClaimLease("worker-a", agora, agora.AddMinutes(5));

        var perdido = false;
        var outboxMessages = new List<OutboxMessage>();
        var repo = new Mock<IProcessamentoRepository>();
        repo.Setup(r => r.RenovarLeaseAsync(
                It.IsAny<Guid>(),
                It.IsAny<string>(),
                It.IsAny<DateTimeOffset>(),
                It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => !perdido);
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);
        SetupStatusFromEntity(repo, entity);

        var outbox = new Mock<IOutboxRepository>();
        outbox.Setup(o => o.AddAsync(It.IsAny<OutboxMessage>(), It.IsAny<CancellationToken>()))
            .Callback<OutboxMessage, CancellationToken>((m, _) => outboxMessages.Add(m))
            .Returns(Task.CompletedTask);

        var factory = new Mock<IProcessamentoEventFactory>();
        factory.Setup(f => f.Iniciado(It.IsAny<Processamento>(), It.IsAny<DateTimeOffset>()))
            .Returns((Processamento _, DateTimeOffset at) =>
                OutboxMessage.Create(Guid.NewGuid(), "processamento-video-atualizado", 1, at, "{\"status\":\"iniciado\"}"));
        factory.Setup(f => f.CriandoZip(It.IsAny<Processamento>(), It.IsAny<DateTimeOffset>()))
            .Returns((Processamento _, DateTimeOffset at) =>
                OutboxMessage.Create(Guid.NewGuid(), "processamento-video-atualizado", 1, at, "{\"status\":\"criandoZip\"}"));

        var storage = new Mock<IObjectStorage>();
        storage.Setup(s => s.ExistsAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        storage.Setup(s => s.UploadAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<Stream>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, string, Stream, string, CancellationToken>((_, key, _, _, _) =>
            {
                if (key == entity.ZipObjectKey)
                {
                    perdido = true;
                }
            })
            .Returns(Task.CompletedTask);
        storage.Setup(s => s.OpenReadAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new MemoryStream([0xFF, 0xD8, 0xFF, 0xD9]));
        storage.Setup(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var extractor = new FakeFrameExtractor(entity.TotalFrames);

        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var downloader = new Mock<IOriginalDownloader>();
        downloader.Setup(d => d.DownloadToFileAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var handler = CreateHandler(
            repo.Object,
            outbox.Object,
            uow.Object,
            storage.Object,
            downloader.Object,
            extractor,
            factory.Object);

        await handler.Handle(new ExecutarProcessamentoCommand(entity.VideoId), CancellationToken.None);

        Assert.NotEqual(StatusProcessamento.Sucesso, entity.Status);
        Assert.Equal(2, outboxMessages.Count);
        factory.Verify(f => f.Sucesso(It.IsAny<Processamento>(), It.IsAny<DateTimeOffset>()), Times.Never);
    }

    [Fact]
    public async Task Handle_CriandoZipCondicionalFalhaSemCancel_Aborta()
    {
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(
            Guid.NewGuid(), Guid.NewGuid(), 30, "https://signed.read", agora, 60, 1_048_576);
        entity.TentarClaimLease("worker-a", agora, agora.AddMinutes(5));
        entity.ConfirmarFrameFonte(0, agora);

        var repo = new Mock<IProcessamentoRepository>();
        SetupLeaseRenewal(repo, true);
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);
        SetupStatusFromEntity(repo, entity);
        repo.Setup(r => r.TryMarcarCriandoZipSeExtraindoFramesAsync(
                entity.VideoId,
                It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var outbox = new Mock<IOutboxRepository>();
        outbox.Setup(o => o.AddAsync(It.IsAny<OutboxMessage>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var factory = new Mock<IProcessamentoEventFactory>();

        var downloader = new Mock<IOriginalDownloader>();
        downloader.Setup(d => d.DownloadToFileAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var handler = CreateHandler(
            repo.Object,
            outbox.Object,
            Mock.Of<IUnitOfWork>(),
            Mock.Of<IObjectStorage>(),
            downloader.Object,
            Mock.Of<IFrameExtractor>(),
            factory.Object);

        await handler.Handle(new ExecutarProcessamentoCommand(entity.VideoId), CancellationToken.None);

        factory.Verify(f => f.CriandoZip(It.IsAny<Processamento>(), It.IsAny<DateTimeOffset>()), Times.Never);
        factory.Verify(f => f.Sucesso(It.IsAny<Processamento>(), It.IsAny<DateTimeOffset>()), Times.Never);
        Assert.Equal(StatusProcessamento.ExtraindoFrames, entity.Status);
    }

    [Fact]
    public async Task Handle_CriandoZipCondicionalFalhaComCancel_PublicaCancelado()
    {
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(
            Guid.NewGuid(), Guid.NewGuid(), 30, "https://signed.read", agora, 60, 1_048_576);
        entity.TentarClaimLease("worker-a", agora, agora.AddMinutes(5));
        entity.ConfirmarFrameFonte(0, agora);

        var statusCalls = 0;
        OutboxMessage? cancelado = null;
        var repo = new Mock<IProcessamentoRepository>();
        SetupLeaseRenewal(repo, true);
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);
        repo.Setup(r => r.GetStatusAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => ++statusCalls == 1
                ? entity.Status
                : StatusProcessamento.CancelamentoSolicitado);
        SetupConditionalStatusUpdates(repo, entity);
        repo.Setup(r => r.TryMarcarCriandoZipSeExtraindoFramesAsync(
                entity.VideoId,
                It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var outbox = new Mock<IOutboxRepository>();
        outbox.Setup(o => o.AddAsync(It.IsAny<OutboxMessage>(), It.IsAny<CancellationToken>()))
            .Callback<OutboxMessage, CancellationToken>((m, _) => cancelado = m)
            .Returns(Task.CompletedTask);

        var factory = new Mock<IProcessamentoEventFactory>();
        factory.Setup(f => f.Cancelado(It.IsAny<Processamento>(), It.IsAny<DateTimeOffset>()))
            .Returns((Processamento _, DateTimeOffset at) =>
                OutboxMessage.Create(Guid.NewGuid(), "processamento-video-atualizado", 1, at, "{\"status\":\"cancelado\"}"));

        var storage = new Mock<IObjectStorage>();
        storage.Setup(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var downloader = new Mock<IOriginalDownloader>();
        downloader.Setup(d => d.DownloadToFileAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var handler = CreateHandler(
            repo.Object,
            outbox.Object,
            Mock.Of<IUnitOfWork>(),
            storage.Object,
            downloader.Object,
            Mock.Of<IFrameExtractor>(),
            factory.Object);

        await handler.Handle(new ExecutarProcessamentoCommand(entity.VideoId), CancellationToken.None);

        Assert.Equal(StatusProcessamento.Cancelado, entity.Status);
        Assert.NotNull(cancelado);
        factory.Verify(f => f.CriandoZip(It.IsAny<Processamento>(), It.IsAny<DateTimeOffset>()), Times.Never);
    }

    [Fact]
    public async Task Handle_CancelamentoCorridaComSucesso_NaoPublicaCancelado()
    {
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 100, "https://signed.read", agora);
        entity.SolicitarCancelamento(agora);

        var repo = new Mock<IProcessamentoRepository>();
        SetupLeaseRenewal(repo, true);
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);
        SetupStatusFromEntity(repo, entity);
        repo.Setup(r => r.TryMarcarCanceladoSeNaoTerminalAsync(
                entity.VideoId,
                It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var outbox = new Mock<IOutboxRepository>(MockBehavior.Strict);

        var handler = CreateHandler(
            repo.Object,
            outbox.Object,
            Mock.Of<IUnitOfWork>(),
            Mock.Of<IObjectStorage>(),
            Mock.Of<IOriginalDownloader>(),
            Mock.Of<IFrameExtractor>(),
            Mock.Of<IProcessamentoEventFactory>());

        await handler.Handle(new ExecutarProcessamentoCommand(entity.VideoId), CancellationToken.None);

        Assert.Equal(StatusProcessamento.CancelamentoSolicitado, entity.Status);
    }

    [Fact]
    public async Task Handle_FalhaCorridaTerminal_NaoPublicaFalha()
    {
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 100, "https://signed.read", agora);
        entity.LimparSignedReadUrl(agora);

        var repo = new Mock<IProcessamentoRepository>();
        SetupLeaseRenewal(repo, true);
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);
        SetupStatusFromEntity(repo, entity);
        repo.Setup(r => r.TryMarcarFalhaSeNaoTerminalAsync(
                entity.VideoId,
                It.IsAny<string>(),
                It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var outbox = new Mock<IOutboxRepository>(MockBehavior.Strict);

        var handler = CreateHandler(
            repo.Object,
            outbox.Object,
            Mock.Of<IUnitOfWork>(),
            Mock.Of<IObjectStorage>(),
            Mock.Of<IOriginalDownloader>(),
            Mock.Of<IFrameExtractor>(),
            Mock.Of<IProcessamentoEventFactory>());

        await handler.Handle(new ExecutarProcessamentoCommand(entity.VideoId), CancellationToken.None);

        Assert.NotEqual(StatusProcessamento.Falha, entity.Status);
    }

    [Fact]
    public async Task Handle_SemEntidade_NaoFazNada()
    {
        var repo = new Mock<IProcessamentoRepository>();
        SetupLeaseRenewal(repo, true);
        repo.Setup(r => r.GetByVideoIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Processamento?)null);
        repo.Setup(r => r.GetStatusAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((StatusProcessamento?)null);

        var downloader = new Mock<IOriginalDownloader>(MockBehavior.Strict);
        var handler = CreateHandler(
            repo.Object,
            Mock.Of<IOutboxRepository>(),
            Mock.Of<IUnitOfWork>(),
            Mock.Of<IObjectStorage>(),
            downloader.Object,
            Mock.Of<IFrameExtractor>(),
            Mock.Of<IProcessamentoEventFactory>());

        await handler.Handle(new ExecutarProcessamentoCommand(Guid.NewGuid()), CancellationToken.None);

        downloader.Verify(
            d => d.DownloadToFileAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
        repo.Verify(
            r => r.TryMarcarSucessoSeCriandoZipAsync(
                It.IsAny<Guid>(),
                It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    private static void SetupLeaseRenewal(Mock<IProcessamentoRepository> repo, bool renovado)
    {
        repo.Setup(r => r.RenovarLeaseAsync(
                It.IsAny<Guid>(),
                It.IsAny<string>(),
                It.IsAny<DateTimeOffset>(),
                It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(renovado);
        repo.Setup(r => r.GetDonoDoLeaseAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("worker-a");
    }

    private static void SetupStatusFromEntity(Mock<IProcessamentoRepository> repo, Processamento entity)
    {
        repo.Setup(r => r.GetStatusAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .Returns((Guid _, CancellationToken _) => Task.FromResult<StatusProcessamento?>(entity.Status));
        SetupConditionalStatusUpdates(repo, entity);
    }

    private static void SetupConditionalStatusUpdates(Mock<IProcessamentoRepository> repo, Processamento entity)
    {
        repo.Setup(r => r.TryMarcarCriandoZipSeExtraindoFramesAsync(
                entity.VideoId,
                It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => entity.Status is StatusProcessamento.ExtraindoFrames);
        repo.Setup(r => r.TryMarcarSucessoSeCriandoZipAsync(
                entity.VideoId,
                It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => entity.Status is StatusProcessamento.CriandoZip);
        repo.Setup(r => r.TryMarcarCanceladoSeNaoTerminalAsync(
                entity.VideoId,
                It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => !entity.EstaTerminal());
        repo.Setup(r => r.TryMarcarFalhaSeNaoTerminalAsync(
                entity.VideoId,
                It.IsAny<string>(),
                It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => !entity.EstaTerminal());
    }

    private static ExecutarProcessamentoCommandHandler CreateHandler(
        IProcessamentoRepository repo,
        IOutboxRepository outbox,
        IUnitOfWork uow,
        IObjectStorage storage,
        IOriginalDownloader downloader,
        IFrameExtractor extractor,
        IProcessamentoEventFactory factory,
        int maxAttempts = 5,
        ILogger<ExecutarProcessamentoCommandHandler>? logger = null) =>
        new(
            repo,
            outbox,
            uow,
            storage,
            downloader,
            extractor,
            factory,
            Options.Create(new StorageOptions { FramesBucket = "fiap-x-processamento-frames" }),
            Options.Create(new CheckpointOptions { EveryNFrames = 10 }),
            Options.Create(new WorkerOptions
            {
                MaxAttempts = maxAttempts,
                LeaseSeconds = 120,
                InstanceId = "worker-a"
            }),
            logger ?? NullLogger<ExecutarProcessamentoCommandHandler>.Instance);
}
