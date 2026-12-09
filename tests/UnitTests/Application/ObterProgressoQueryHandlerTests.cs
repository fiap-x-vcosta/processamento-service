using Application.Abstractions.Persistence;
using Application.UseCases.Processamento.Queries.ObterProgresso;
using Domain.Entities;
using Domain.Exceptions;
using Moq;

namespace UnitTests.Application;

public sealed class ObterProgressoQueryHandlerTests
{
    [Fact]
    public async Task Handle_RetornaProgresso()
    {
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 300, "https://signed.read", agora);
        entity.ConfirmarFrameFonte(0, agora);

        var repo = new Mock<IProcessamentoRepository>();
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);

        var handler = new ObterProgressoQueryHandler(repo.Object);
        var result = await handler.Handle(
            new ObterProgressoQuery { VideoId = entity.VideoId, UserId = entity.UserId },
            CancellationToken.None);

        Assert.Equal(entity.VideoId, result.VideoId);
        Assert.Equal(0, result.UltimoFrameProcessado);
        Assert.Equal(300, result.TotalFrames);
        Assert.Equal(entity.ProgressoPercentual, result.ProgressoPercentual);
    }

    [Fact]
    public async Task Handle_NaoEncontrado_Lanca()
    {
        var repo = new Mock<IProcessamentoRepository>();
        repo.Setup(r => r.GetByVideoIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Processamento?)null);

        var handler = new ObterProgressoQueryHandler(repo.Object);
        await Assert.ThrowsAsync<DomainNotFoundException>(() =>
            handler.Handle(
                new ObterProgressoQuery { VideoId = Guid.NewGuid(), UserId = Guid.NewGuid() },
                CancellationToken.None));
    }

    [Fact]
    public async Task Handle_OutroUsuario_LancaNotFound()
    {
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 300, "https://signed.read", agora);

        var repo = new Mock<IProcessamentoRepository>();
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);

        var handler = new ObterProgressoQueryHandler(repo.Object);
        await Assert.ThrowsAsync<DomainNotFoundException>(() =>
            handler.Handle(
                new ObterProgressoQuery { VideoId = entity.VideoId, UserId = Guid.NewGuid() },
                CancellationToken.None));
    }
}
