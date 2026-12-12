using Application.UseCases.Processamento.Commands.AceitarHandoff;
using BuildingBlocks.Events;
using BuildingBlocks.Messaging;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace Infrastructure.Messaging;

public sealed class UploadVideoAtualizadoConsumer(IServiceScopeFactory scopeFactory)
    : IIntegrationEventConsumer<UploadVideoAtualizadoData>
{
    public string EventType => EventTypes.UploadVideoAtualizado;

    public async Task HandleAsync(
        EventEnvelope<UploadVideoAtualizadoData> envelope,
        CancellationToken cancellationToken)
    {
        if (envelope.Data.Etapa is not UploadEtapa.Persistencia
            || envelope.Data.Resultado is not UploadResultado.Sucesso)
        {
            return;
        }

        if (envelope.Data.TotalFrames is null or <= 0
            || string.IsNullOrWhiteSpace(envelope.Data.SignedReadUrl))
        {
            return;
        }

        using var scope = scopeFactory.CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        await mediator.Send(
            new AceitarHandoffCommand
            {
                EventId = envelope.EventId,
                VideoId = envelope.Data.VideoId,
                UserId = envelope.Data.UserId,
                TotalFrames = envelope.Data.TotalFrames.Value,
                SignedReadUrl = envelope.Data.SignedReadUrl,
                VideoDuracaoSegundos = envelope.Data.DuracaoSegundos,
                VideoTamanhoBytes = envelope.Data.TamanhoBytes
            },
            cancellationToken);
    }
}
