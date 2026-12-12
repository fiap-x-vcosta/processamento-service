using MediatR;

namespace Application.UseCases.Processamento.Commands.AceitarHandoff;

public sealed class AceitarHandoffCommand : IRequest
{
    public required Guid EventId { get; init; }

    public required Guid VideoId { get; init; }

    public required Guid UserId { get; init; }

    public required int TotalFrames { get; init; }

    public required string SignedReadUrl { get; init; }

    public double? VideoDuracaoSegundos { get; init; }

    public long? VideoTamanhoBytes { get; init; }
}
