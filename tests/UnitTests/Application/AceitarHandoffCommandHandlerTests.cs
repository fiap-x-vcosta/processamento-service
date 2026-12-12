using Microsoft.Extensions.Logging.Abstractions;
using Application.Abstractions.Persistence;
using Application.UseCases.Processamento.Commands.AceitarHandoff;
using Domain.Entities;
using Moq;

namespace UnitTests.Application;

public sealed class AceitarHandoffCommandHandlerTests
{
    [Fact]
    public async Task Handle_CriaProcessamentoEInbox()
    {
        Processamento? added = null;
        InboxMessage? inboxMsg = null;
        var videoId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var eventId = Guid.NewGuid();

        var repo = new Mock<IProcessamentoRepository>();
        repo.Setup(r => r.GetByVideoIdAsync(videoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Processamento?)null);
        repo.Setup(r => r.AddAsync(It.IsAny<Processamento>(), It.IsAny<CancellationToken>()))
            .Callback<Processamento, CancellationToken>((p, _) => added = p)
            .Returns(Task.CompletedTask);

        var inbox = new Mock<IInboxRepository>();
        inbox.Setup(i => i.ExistsAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        inbox.Setup(i => i.AddAsync(It.IsAny<InboxMessage>(), It.IsAny<CancellationToken>()))
            .Callback<InboxMessage, CancellationToken>((m, _) => inboxMsg = m)
            .Returns(Task.CompletedTask);

        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var handler = new AceitarHandoffCommandHandler(repo.Object, inbox.Object, uow.Object, NullLogger<AceitarHandoffCommandHandler>.Instance);
        await handler.Handle(
            new AceitarHandoffCommand
            {
                EventId = eventId,
                VideoId = videoId,
                UserId = userId,
                TotalFrames = 90,
                SignedReadUrl = "https://signed.read/original",
                VideoDuracaoSegundos = 42.5,
                VideoTamanhoBytes = 2048
            },
            CancellationToken.None);

        Assert.NotNull(added);
        Assert.Equal(videoId, added.VideoId);
        Assert.Equal(90, added.TotalFrames);
        Assert.Equal("https://signed.read/original", added.SignedReadUrl);
        Assert.Equal(42.5, added.VideoDuracaoSegundos);
        Assert.Equal(2048, added.VideoTamanhoBytes);
        Assert.NotNull(inboxMsg);
        Assert.Equal(eventId, inboxMsg.EventId);
        uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_EventoDuplicado_NaoCria()
    {
        var eventId = Guid.NewGuid();
        var inbox = new Mock<IInboxRepository>();
        inbox.Setup(i => i.ExistsAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var repo = new Mock<IProcessamentoRepository>(MockBehavior.Strict);
        var uow = new Mock<IUnitOfWork>(MockBehavior.Strict);

        var handler = new AceitarHandoffCommandHandler(repo.Object, inbox.Object, uow.Object, NullLogger<AceitarHandoffCommandHandler>.Instance);
        await handler.Handle(
            new AceitarHandoffCommand
            {
                EventId = eventId,
                VideoId = Guid.NewGuid(),
                UserId = Guid.NewGuid(),
                TotalFrames = 10,
                SignedReadUrl = "https://signed.read"
            },
            CancellationToken.None);

        inbox.Verify(i => i.AddAsync(It.IsAny<InboxMessage>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_JaExistente_SoInbox()
    {
        var eventId = Guid.NewGuid();
        var existing = Processamento.Criar(
            Guid.NewGuid(),
            Guid.NewGuid(),
            50,
            "https://signed.read",
            DateTimeOffset.UtcNow);

        var repo = new Mock<IProcessamentoRepository>();
        repo.Setup(r => r.GetByVideoIdAsync(existing.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);

        var inbox = new Mock<IInboxRepository>();
        inbox.Setup(i => i.ExistsAsync(eventId, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        inbox.Setup(i => i.AddAsync(It.IsAny<InboxMessage>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var handler = new AceitarHandoffCommandHandler(repo.Object, inbox.Object, uow.Object, NullLogger<AceitarHandoffCommandHandler>.Instance);
        await handler.Handle(
            new AceitarHandoffCommand
            {
                EventId = eventId,
                VideoId = existing.VideoId,
                UserId = existing.UserId,
                TotalFrames = 50,
                SignedReadUrl = "https://signed.read"
            },
            CancellationToken.None);

        repo.Verify(r => r.AddAsync(It.IsAny<Processamento>(), It.IsAny<CancellationToken>()), Times.Never);
        inbox.Verify(i => i.AddAsync(It.IsAny<InboxMessage>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
