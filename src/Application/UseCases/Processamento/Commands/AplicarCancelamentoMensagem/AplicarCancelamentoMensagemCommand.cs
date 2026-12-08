using MediatR;

namespace Application.UseCases.Processamento.Commands.AplicarCancelamentoMensagem;

public sealed class AplicarCancelamentoMensagemCommand : IRequest
{
    public required Guid EventId { get; init; }

    public required Guid VideoId { get; init; }

    public required Guid UserId { get; init; }
}
