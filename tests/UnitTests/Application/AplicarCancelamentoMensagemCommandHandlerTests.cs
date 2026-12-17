using Microsoft.Extensions.Logging.Abstractions;
using Application.Abstractions.Persistence;
using Application.UseCases.Processamento.Commands.AplicarCancelamentoMensagem;
using Domain.Entities;
using Domain.Enums;
using Moq;

namespace UnitTests.Application;

public sealed class AplicarCancelamentoMensagemCommandHandlerTests
{
    [Fact]
    public async Task Handle_SolicitaCancelamentoQuandoEnfileirado()
    {
        var eventId = Guid.NewGuid();
        var entity = Processamento.Criar(
            Guid.NewGuid(),
            Guid.NewGuid(),
            100,
            "https://signed.read",
            DateTimeOffset.UtcNow);

        var repo = new Mock<IProcessamentoRepository>();
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);
        repo.Setup(r => r.TrySolicitarCancelamentoSeAtivoAsync(
                entity.VideoId,
                It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var inbox = new Mock<IInboxRepository>();
        inbox.Setup(i => i.ExistsAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        inbox.Setup(i => i.AddAsync(It.IsAny<InboxMessage>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var handler = new AplicarCancelamentoMensagemCommandHandler(
            repo.Object,
            inbox.Object,
            uow.Object,
            NullLogger<AplicarCancelamentoMensagemCommandHandler>.Instance);
        await handler.Handle(
            new AplicarCancelamentoMensagemCommand
            {
                EventId = eventId,
                VideoId = entity.VideoId,
                UserId = entity.UserId
            },
            CancellationToken.None);

        repo.Verify(
            r => r.TrySolicitarCancelamentoSeAtivoAsync(
                entity.VideoId,
                It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
        uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_JaEmSucesso_SoInbox()
    {
        var eventId = Guid.NewGuid();
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 30, "https://signed.read", agora, 60, 1_048_576);
        entity.TentarClaimLease("worker-a", agora, agora.AddMinutes(5));
        entity.ConfirmarFrameFonte(0, agora);
        entity.MarcarCriandoZip(agora);
        entity.MarcarSucesso(agora);

        var repo = new Mock<IProcessamentoRepository>();
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);
        repo.Setup(r => r.TrySolicitarCancelamentoSeAtivoAsync(
                entity.VideoId,
                It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var inbox = new Mock<IInboxRepository>();
        inbox.Setup(i => i.ExistsAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        inbox.Setup(i => i.AddAsync(It.IsAny<InboxMessage>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var handler = new AplicarCancelamentoMensagemCommandHandler(
            repo.Object,
            inbox.Object,
            uow.Object,
            NullLogger<AplicarCancelamentoMensagemCommandHandler>.Instance);
        await handler.Handle(
            new AplicarCancelamentoMensagemCommand
            {
                EventId = eventId,
                VideoId = entity.VideoId,
                UserId = entity.UserId
            },
            CancellationToken.None);

        Assert.Equal(StatusProcessamento.Sucesso, entity.Status);
        inbox.Verify(i => i.AddAsync(It.IsAny<InboxMessage>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_UserIdDivergente_SoInbox()
    {
        var eventId = Guid.NewGuid();
        var entity = Processamento.Criar(
            Guid.NewGuid(),
            Guid.NewGuid(),
            100,
            "https://signed.read",
            DateTimeOffset.UtcNow);

        var repo = new Mock<IProcessamentoRepository>();
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);

        var inbox = new Mock<IInboxRepository>();
        inbox.Setup(i => i.ExistsAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        inbox.Setup(i => i.AddAsync(It.IsAny<InboxMessage>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var handler = new AplicarCancelamentoMensagemCommandHandler(
            repo.Object,
            inbox.Object,
            uow.Object,
            NullLogger<AplicarCancelamentoMensagemCommandHandler>.Instance);
        await handler.Handle(
            new AplicarCancelamentoMensagemCommand
            {
                EventId = eventId,
                VideoId = entity.VideoId,
                UserId = Guid.NewGuid()
            },
            CancellationToken.None);

        Assert.Equal(StatusProcessamento.Enfileirado, entity.Status);
        repo.Verify(
            r => r.TrySolicitarCancelamentoSeAtivoAsync(
                It.IsAny<Guid>(),
                It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
        inbox.Verify(i => i.AddAsync(It.IsAny<InboxMessage>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_Duplicado_NaoAltera()
    {
        var eventId = Guid.NewGuid();
        var inbox = new Mock<IInboxRepository>();
        inbox.Setup(i => i.ExistsAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var handler = new AplicarCancelamentoMensagemCommandHandler(
            new Mock<IProcessamentoRepository>(MockBehavior.Strict).Object,
            inbox.Object,
            new Mock<IUnitOfWork>(MockBehavior.Strict).Object,
            NullLogger<AplicarCancelamentoMensagemCommandHandler>.Instance);

        await handler.Handle(
            new AplicarCancelamentoMensagemCommand
            {
                EventId = eventId,
                VideoId = Guid.NewGuid(),
                UserId = Guid.NewGuid()
            },
            CancellationToken.None);
    }
}
