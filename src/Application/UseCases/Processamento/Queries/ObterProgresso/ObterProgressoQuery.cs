using Domain.Enums;
using MediatR;

namespace Application.UseCases.Processamento.Queries.ObterProgresso;

public sealed class ObterProgressoQuery : IRequest<ObterProgressoResult>
{
    public required Guid VideoId { get; init; }

    public required Guid UserId { get; init; }
}

public sealed class ObterProgressoResult
{
    public required Guid VideoId { get; init; }

    public required StatusProcessamento Status { get; init; }

    public required int UltimoFrameProcessado { get; init; }

    public required int TotalFrames { get; init; }

    public required int ProgressoPercentual { get; init; }
}
