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

        var inbox = new Mock<IInboxRepository>();
        inbox.Setup(i => i.ExistsAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        inbox.Setup(i => i.AddAsync(It.IsAny<InboxMessage>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var handler = new AplicarCancelamentoMensagemCommandHandler(repo.Object, inbox.Object, uow.Object, NullLogger<AplicarCancelamentoMensagemCommandHandler>.Instance);
        await handler.Handle(
            new AplicarCancelamentoMensagemCommand
            {
                EventId = eventId,
                VideoId = entity.VideoId,
                UserId = entity.UserId
            },
            CancellationToken.None);

        Assert.Equal(StatusProcessamento.CancelamentoSolicitado, entity.Status);
        uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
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

        var handler = new AplicarCancelamentoMensagemCommandHandler(repo.Object, inbox.Object, uow.Object, NullLogger<AplicarCancelamentoMensagemCommandHandler>.Instance);
        await handler.Handle(
            new AplicarCancelamentoMensagemCommand
            {
                EventId = eventId,
                VideoId = entity.VideoId,
                UserId = Guid.NewGuid()
            },
            CancellationToken.None);

        Assert.Equal(StatusProcessamento.Enfileirado, entity.Status);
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
