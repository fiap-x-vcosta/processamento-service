using Application.Abstractions.Persistence;
using Application.Abstractions.Storage;
using Application.Options;
using Application.UseCases.Processamento.Queries.ObterZipUrl;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.Extensions.Options;
using Moq;

namespace UnitTests.Application;

public sealed class ObterZipUrlQueryHandlerTests
{
    [Fact]
    public async Task Handle_Sucesso_RetornaUrl()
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
        storage.Setup(s => s.ExistsAsync(
                "fiap-x-processamento-frames",
                entity.ZipObjectKey,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        storage.Setup(s => s.CreateSignedReadUrlAsync(
                "fiap-x-processamento-frames",
                entity.ZipObjectKey,
                It.IsAny<TimeSpan>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync("https://signed");

        var handler = new ObterZipUrlQueryHandler(
            repo.Object,
            storage.Object,
            Options.Create(new StorageOptions()));

        var result = await handler.Handle(
            new ObterZipUrlQuery { VideoId = entity.VideoId, UserId = userId },
            CancellationToken.None);

        Assert.Equal("https://signed", result.SignedUrl);
    }

    [Fact]
    public async Task Handle_NaoSucesso_Conflito()
    {
        var agora = DateTimeOffset.UtcNow;
        var userId = Guid.NewGuid();
        var entity = Processamento.Criar(Guid.NewGuid(), userId, 30, "https://signed.read", agora);

        var repo = new Mock<IProcessamentoRepository>();
        repo.Setup(r => r.GetByVideoIdAsync(entity.VideoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);

        var handler = new ObterZipUrlQueryHandler(
            repo.Object,
            Mock.Of<IObjectStorage>(),
            Options.Create(new StorageOptions()));

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            handler.Handle(
                new ObterZipUrlQuery { VideoId = entity.VideoId, UserId = userId },
                CancellationToken.None));
    }
}
