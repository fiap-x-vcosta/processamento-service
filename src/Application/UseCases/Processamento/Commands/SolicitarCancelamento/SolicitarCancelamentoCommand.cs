using MediatR;

namespace Application.UseCases.Processamento.Commands.SolicitarCancelamento;

public sealed class SolicitarCancelamentoCommand : IRequest
{
    public required Guid VideoId { get; init; }

    public required Guid UserId { get; init; }
}
