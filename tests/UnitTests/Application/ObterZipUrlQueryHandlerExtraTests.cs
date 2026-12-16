using Application.Abstractions.Persistence;
using Application.Abstractions.Storage;
using Application.Options;
using Application.UseCases.Processamento.Queries.ObterZipUrl;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.Extensions.Options;
using Moq;

namespace UnitTests.Application;

public sealed class ObterZipUrlQueryHandlerExtraTests
{
    [Fact]
    public async Task Handle_UserIdDivergente_NotFound()
    {
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 30, "https://signed.read", agora);
        entity.ConfirmarFrameFonte(0, agora);
        entity.MarcarCriandoZip(agora);
        entity.MarcarSucesso(agora);

        var repo = new Mock<IProcessamentoRepository>();
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);

        var handler = new ObterZipUrlQueryHandler(
            repo.Object,
            Mock.Of<IObjectStorage>(),
            Options.Create(new StorageOptions()));

        await Assert.ThrowsAsync<DomainNotFoundException>(() =>
            handler.Handle(
                new ObterZipUrlQuery { VideoId = entity.VideoId, UserId = Guid.NewGuid() },
                CancellationToken.None));
    }

    [Fact]
    public async Task Handle_ZipAusente_NotFound()
    {
        var agora = DateTimeOffset.UtcNow;
        var userId = Guid.NewGuid();
        var entity = Processamento.Criar(Guid.NewGuid(), userId, 30, "https://signed.read", agora);
        entity.ConfirmarFrameFonte(0, agora);
        entity.MarcarCriandoZip(agora);
        entity.MarcarSucesso(agora);

        var repo = new Mock<IProcessamentoRepository>();
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);

        var storage = new Mock<IObjectStorage>();
        storage.Setup(s => s.ExistsAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var handler = new ObterZipUrlQueryHandler(
            repo.Object,
            storage.Object,
            Options.Create(new StorageOptions()));

        await Assert.ThrowsAsync<DomainNotFoundException>(() =>
            handler.Handle(
                new ObterZipUrlQuery { VideoId = entity.VideoId, UserId = userId },
                CancellationToken.None));
    }

    [Fact]
    public async Task Handle_NaoEncontrado_Lanca()
    {
        var repo = new Mock<IProcessamentoRepository>();
        repo.Setup(r => r.GetByVideoIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Processamento?)null);

        var handler = new ObterZipUrlQueryHandler(
            repo.Object,
            Mock.Of<IObjectStorage>(),
            Options.Create(new StorageOptions()));

        await Assert.ThrowsAsync<DomainNotFoundException>(() =>
            handler.Handle(
                new ObterZipUrlQuery { VideoId = Guid.NewGuid(), UserId = Guid.NewGuid() },
                CancellationToken.None));
    }
}
