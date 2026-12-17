using Microsoft.Extensions.Logging.Abstractions;
using Application.Abstractions.Messaging;
using Application.Abstractions.Persistence;
using Application.UseCases.Processamento.Commands.SolicitarCancelamento;
using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using Moq;

namespace UnitTests.Application;

public sealed class SolicitarCancelamentoCommandHandlerTests
{
    [Fact]
    public async Task Handle_SolicitaEPublicaOutbox()
    {
        var agora = DateTimeOffset.UtcNow;
        var userId = Guid.NewGuid();
        var entity = Processamento.Criar(Guid.NewGuid(), userId, 100, "https://signed.read", agora);
        OutboxMessage? captured = null;

        var repo = new Mock<IProcessamentoRepository>();
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);
        repo.Setup(r => r.TrySolicitarCancelamentoSeAtivoAsync(
                entity.VideoId,
                It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var outbox = new Mock<IOutboxRepository>();
        outbox.Setup(o => o.AddAsync(It.IsAny<OutboxMessage>(), It.IsAny<CancellationToken>()))
            .Callback<OutboxMessage, CancellationToken>((m, _) => captured = m)
            .Returns(Task.CompletedTask);

        var factory = new Mock<IProcessamentoEventFactory>();
        factory.Setup(f => f.CancelamentoSolicitado(entity, It.IsAny<DateTimeOffset>()))
            .Returns((Processamento _, DateTimeOffset at) =>
                OutboxMessage.Create(Guid.NewGuid(), "cancelamento-solicitado", 1, at, "{}"));

        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var handler = new SolicitarCancelamentoCommandHandler(
            repo.Object,
            outbox.Object,
            factory.Object,
            uow.Object,
            NullLogger<SolicitarCancelamentoCommandHandler>.Instance);

        await handler.Handle(
            new SolicitarCancelamentoCommand { VideoId = entity.VideoId, UserId = userId },
            CancellationToken.None);

        Assert.Equal(StatusProcessamento.CancelamentoSolicitado, entity.Status);
        Assert.NotNull(captured);
        uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_JaEmSucesso_LancaConflict()
    {
        var agora = DateTimeOffset.UtcNow;
        var userId = Guid.NewGuid();
        var entity = Processamento.Criar(Guid.NewGuid(), userId, 30, "https://signed.read", agora, 60, 1_048_576);
        entity.TentarClaimLease("worker-a", agora, agora.AddMinutes(5));
        entity.ConfirmarFrameFonte(0, agora);
        entity.MarcarCriandoZip(agora);
        entity.MarcarSucesso(agora);

        var repo = new Mock<IProcessamentoRepository>();
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);

        var handler = new SolicitarCancelamentoCommandHandler(
            repo.Object,
            Mock.Of<IOutboxRepository>(),
            Mock.Of<IProcessamentoEventFactory>(),
            Mock.Of<IUnitOfWork>(),
            NullLogger<SolicitarCancelamentoCommandHandler>.Instance);

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            handler.Handle(
                new SolicitarCancelamentoCommand { VideoId = entity.VideoId, UserId = userId },
                CancellationToken.None));
    }

    [Fact]
    public async Task Handle_UserIdDivergente_NotFound()
    {
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 100, "https://signed.read", DateTimeOffset.UtcNow);
        var repo = new Mock<IProcessamentoRepository>();
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);

        var handler = new SolicitarCancelamentoCommandHandler(
            repo.Object,
            Mock.Of<IOutboxRepository>(),
            Mock.Of<IProcessamentoEventFactory>(),
            Mock.Of<IUnitOfWork>(),
            NullLogger<SolicitarCancelamentoCommandHandler>.Instance);

        await Assert.ThrowsAsync<DomainNotFoundException>(() =>
            handler.Handle(
                new SolicitarCancelamentoCommand { VideoId = entity.VideoId, UserId = Guid.NewGuid() },
                CancellationToken.None));
    }

    [Fact]
    public async Task Handle_NaoEncontrado_Lanca()
    {
        var repo = new Mock<IProcessamentoRepository>();
        repo.Setup(r => r.GetByVideoIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Processamento?)null);

        var handler = new SolicitarCancelamentoCommandHandler(
            repo.Object,
            Mock.Of<IOutboxRepository>(),
            Mock.Of<IProcessamentoEventFactory>(),
            Mock.Of<IUnitOfWork>(),
            NullLogger<SolicitarCancelamentoCommandHandler>.Instance);

        await Assert.ThrowsAsync<DomainNotFoundException>(() =>
            handler.Handle(
                new SolicitarCancelamentoCommand { VideoId = Guid.NewGuid(), UserId = Guid.NewGuid() },
                CancellationToken.None));
    }

    [Fact]
    public async Task Handle_JaCancelamentoSolicitado_Idempotente()
    {
        var agora = DateTimeOffset.UtcNow;
        var userId = Guid.NewGuid();
        var entity = Processamento.Criar(Guid.NewGuid(), userId, 100, "https://signed.read", agora);
        entity.SolicitarCancelamento(agora);

        var repo = new Mock<IProcessamentoRepository>();
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);

        var outbox = new Mock<IOutboxRepository>(MockBehavior.Strict);
        var uow = new Mock<IUnitOfWork>(MockBehavior.Strict);

        var handler = new SolicitarCancelamentoCommandHandler(
            repo.Object,
            outbox.Object,
            Mock.Of<IProcessamentoEventFactory>(),
            uow.Object,
            NullLogger<SolicitarCancelamentoCommandHandler>.Instance);

        await handler.Handle(
            new SolicitarCancelamentoCommand { VideoId = entity.VideoId, UserId = userId },
            CancellationToken.None);

        Assert.Equal(StatusProcessamento.CancelamentoSolicitado, entity.Status);
    }

    [Fact]
    public async Task Handle_CorridaJaCancelamentoSolicitado_Idempotente()
    {
        var agora = DateTimeOffset.UtcNow;
        var userId = Guid.NewGuid();
        var entity = Processamento.Criar(Guid.NewGuid(), userId, 100, "https://signed.read", agora);

        var repo = new Mock<IProcessamentoRepository>();
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);
        repo.Setup(r => r.TrySolicitarCancelamentoSeAtivoAsync(
                entity.VideoId,
                It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        repo.Setup(r => r.GetStatusAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(StatusProcessamento.CancelamentoSolicitado);

        var handler = new SolicitarCancelamentoCommandHandler(
            repo.Object,
            Mock.Of<IOutboxRepository>(MockBehavior.Strict),
            Mock.Of<IProcessamentoEventFactory>(),
            Mock.Of<IUnitOfWork>(MockBehavior.Strict),
            NullLogger<SolicitarCancelamentoCommandHandler>.Instance);

        await handler.Handle(
            new SolicitarCancelamentoCommand { VideoId = entity.VideoId, UserId = userId },
            CancellationToken.None);

        Assert.Equal(StatusProcessamento.Enfileirado, entity.Status);
    }

    [Fact]
    public async Task Handle_CorridaJaEmSucesso_LancaConflict()
    {
        var agora = DateTimeOffset.UtcNow;
        var userId = Guid.NewGuid();
        var entity = Processamento.Criar(Guid.NewGuid(), userId, 100, "https://signed.read", agora);

        var repo = new Mock<IProcessamentoRepository>();
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);
        repo.Setup(r => r.TrySolicitarCancelamentoSeAtivoAsync(
                entity.VideoId,
                It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        repo.Setup(r => r.GetStatusAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(StatusProcessamento.Sucesso);

        var handler = new SolicitarCancelamentoCommandHandler(
            repo.Object,
            Mock.Of<IOutboxRepository>(),
            Mock.Of<IProcessamentoEventFactory>(),
            Mock.Of<IUnitOfWork>(),
            NullLogger<SolicitarCancelamentoCommandHandler>.Instance);

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            handler.Handle(
                new SolicitarCancelamentoCommand { VideoId = entity.VideoId, UserId = userId },
                CancellationToken.None));
    }

    [Fact]
    public async Task Handle_CorridaStatusInesperado_Lanca()
    {
        var agora = DateTimeOffset.UtcNow;
        var userId = Guid.NewGuid();
        var entity = Processamento.Criar(Guid.NewGuid(), userId, 100, "https://signed.read", agora);

        var repo = new Mock<IProcessamentoRepository>();
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);
        repo.Setup(r => r.TrySolicitarCancelamentoSeAtivoAsync(
                entity.VideoId,
                It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        repo.Setup(r => r.GetStatusAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(StatusProcessamento.ExtraindoFrames);

        var handler = new SolicitarCancelamentoCommandHandler(
            repo.Object,
            Mock.Of<IOutboxRepository>(),
            Mock.Of<IProcessamentoEventFactory>(),
            Mock.Of<IUnitOfWork>(),
            NullLogger<SolicitarCancelamentoCommandHandler>.Instance);

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            handler.Handle(
                new SolicitarCancelamentoCommand { VideoId = entity.VideoId, UserId = userId },
                CancellationToken.None));
    }
}
