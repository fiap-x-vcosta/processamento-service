using Application.UseCases.Processamento.Commands.SolicitarCancelamento;
using Application.UseCases.Processamento.Queries.ObterProgresso;
using Application.UseCases.Processamento.Queries.ObterZipUrl;
using BuildingBlocks.Http.Auth;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.SystemApi.Videos;

[ApiController]
[AllowAnonymous]
[ServiceKeyAuthorize]
[Route("system/processamento/videos")]
public sealed class ProcessamentoVideosController(IMediator mediator) : ControllerBase
{
    [HttpGet("{videoId:guid}/progresso")]
    public async Task<IActionResult> ObterProgresso(
        Guid videoId,
        [FromQuery] Guid userId,
        CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty)
        {
            return BadRequest(new { title = "Bad Request", detail = "Query userId é obrigatório." });
        }

        var result = await mediator.Send(
            new ObterProgressoQuery { VideoId = videoId, UserId = userId },
            cancellationToken);

        return Ok(new
        {
            videoId = result.VideoId,
            status = result.Status,
            ultimoFrameProcessado = result.UltimoFrameProcessado,
            totalFrames = result.TotalFrames,
            progressoPercentual = result.ProgressoPercentual
        });
    }

    [HttpGet("{videoId:guid}/zip")]
    public async Task<IActionResult> ObterZip(
        Guid videoId,
        [FromQuery] Guid userId,
        CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty)
        {
            return BadRequest(new { title = "Bad Request", detail = "Query userId é obrigatório." });
        }

        var result = await mediator.Send(
            new ObterZipUrlQuery { VideoId = videoId, UserId = userId },
            cancellationToken);

        return Ok(new
        {
            videoId = result.VideoId,
            signedUrl = result.SignedUrl
        });
    }

    [HttpPost("{videoId:guid}/cancelamento")]
    public async Task<IActionResult> SolicitarCancelamento(
        Guid videoId,
        [FromBody] CancelamentoRequest request,
        CancellationToken cancellationToken)
    {
        if (request.VideoId != Guid.Empty && request.VideoId != videoId)
        {
            return BadRequest();
        }

        await mediator.Send(
            new SolicitarCancelamentoCommand
            {
                VideoId = videoId,
                UserId = request.UserId
            },
            cancellationToken);

        return Accepted();
    }
}
