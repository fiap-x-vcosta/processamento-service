using Application.UseCases.Processamento.Commands.AplicarCancelamentoMensagem;
using BuildingBlocks.Events;
using BuildingBlocks.Messaging;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace Infrastructure.Messaging;

public sealed class CancelamentoSolicitadoConsumer(IServiceScopeFactory scopeFactory)
    : IIntegrationEventConsumer<CancelamentoSolicitadoData>
{
    public string EventType => EventTypes.CancelamentoSolicitado;

    public async Task HandleAsync(
        EventEnvelope<CancelamentoSolicitadoData> envelope,
        CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        await mediator.Send(
            new AplicarCancelamentoMensagemCommand
            {
                EventId = envelope.EventId,
                VideoId = envelope.Data.VideoId,
                UserId = envelope.Data.UserId
            },
            cancellationToken);
    }
}
