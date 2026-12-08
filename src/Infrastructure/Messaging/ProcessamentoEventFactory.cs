using Application.Abstractions.Messaging;
using BuildingBlocks.Events;
using Domain.Entities;

namespace Infrastructure.Messaging;

public sealed class ProcessamentoEventFactory : IProcessamentoEventFactory
{
    public OutboxMessage CancelamentoSolicitado(Processamento processamento, DateTimeOffset requestedAt)
    {
        var envelope = new EventEnvelope<CancelamentoSolicitadoData>
        {
            EventId = Guid.NewGuid(),
            Type = EventTypes.CancelamentoSolicitado,
            Version = 1,
            OccurredAt = requestedAt,
            Data = new CancelamentoSolicitadoData
            {
                VideoId = processamento.VideoId,
                UserId = processamento.UserId,
                RequestedAt = requestedAt
            }
        };

        return OutboxMessage.Create(
            envelope.EventId,
            envelope.Type,
            envelope.Version,
            envelope.OccurredAt,
            EventJson.Serialize(envelope));
    }
}
