using Application.Abstractions.Persistence;
using Domain.Exceptions;
using MediatR;

namespace Application.UseCases.Processamento.Queries.ObterProgresso;

public sealed class ObterProgressoQueryHandler(IProcessamentoRepository processamentos)
    : IRequestHandler<ObterProgressoQuery, ObterProgressoResult>
{
    public async Task<ObterProgressoResult> Handle(
        ObterProgressoQuery request,
        CancellationToken cancellationToken)
    {
        var entity = await processamentos.GetByVideoIdAsync(request.VideoId, cancellationToken)
            ?? throw new DomainNotFoundException("Processamento não encontrado.");

        if (entity.UserId != request.UserId)
        {
            throw new DomainNotFoundException("Processamento não encontrado.");
        }

        return new ObterProgressoResult
        {
            VideoId = entity.VideoId,
            Status = entity.Status,
            UltimoFrameProcessado = entity.UltimoFrameProcessado,
            TotalFrames = entity.TotalFrames,
            ProgressoPercentual = entity.ProgressoPercentual
        };
    }
}
