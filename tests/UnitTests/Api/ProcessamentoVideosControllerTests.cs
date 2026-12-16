using Api.Controllers.SystemApi.Videos;
using Application.UseCases.Processamento.Commands.SolicitarCancelamento;
using Application.UseCases.Processamento.Queries.ObterProgresso;
using Application.UseCases.Processamento.Queries.ObterZipUrl;
using Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace UnitTests.Api;

public sealed class ProcessamentoVideosControllerTests
{
    [Fact]
    public async Task ObterProgresso_Ok()
    {
        var videoId = Guid.NewGuid();
        var mediator = new Mock<IMediator>();
        mediator.Setup(m => m.Send(It.IsAny<ObterProgressoQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ObterProgressoResult
            {
                VideoId = videoId,
                Status = StatusProcessamento.ExtraindoFrames,
                UltimoFrameProcessado = 30,
                TotalFrames = 300,
                ProgressoPercentual = 10
            });

        var controller = new ProcessamentoVideosController(mediator.Object);
        var result = await controller.ObterProgresso(videoId, Guid.NewGuid(), CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public async Task ObterProgresso_SemUserId_BadRequest()
    {
        var controller = new ProcessamentoVideosController(Mock.Of<IMediator>());
        var result = await controller.ObterProgresso(Guid.NewGuid(), Guid.Empty, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task ObterZip_Ok()
    {
        var videoId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var mediator = new Mock<IMediator>();
        mediator.Setup(m => m.Send(It.IsAny<ObterZipUrlQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ObterZipUrlResult { VideoId = videoId, SignedUrl = "https://x" });

        var controller = new ProcessamentoVideosController(mediator.Object);
        var result = await controller.ObterZip(videoId, userId, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public async Task ObterZip_UserIdVazio_BadRequest()
    {
        var mediator = new Mock<IMediator>(MockBehavior.Strict);
        var controller = new ProcessamentoVideosController(mediator.Object);
        var result = await controller.ObterZip(Guid.NewGuid(), Guid.Empty, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Cancelamento_Accepted()
    {
        var videoId = Guid.NewGuid();
        var mediator = new Mock<IMediator>();
        mediator.Setup(m => m.Send(It.IsAny<SolicitarCancelamentoCommand>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var controller = new ProcessamentoVideosController(mediator.Object);
        var result = await controller.SolicitarCancelamento(
            videoId,
            new CancelamentoRequest { VideoId = videoId, UserId = Guid.NewGuid() },
            CancellationToken.None);

        Assert.IsType<AcceptedResult>(result);
    }

    [Fact]
    public async Task Cancelamento_VideoIdDivergente_BadRequest()
    {
        var controller = new ProcessamentoVideosController(Mock.Of<IMediator>());
        var result = await controller.SolicitarCancelamento(
            Guid.NewGuid(),
            new CancelamentoRequest { VideoId = Guid.NewGuid(), UserId = Guid.NewGuid() },
            CancellationToken.None);

        Assert.IsType<BadRequestResult>(result);
    }
}
