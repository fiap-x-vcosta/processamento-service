using Application.Abstractions.Messaging;
using BuildingBlocks.Events;
using BuildingBlocks.Http.Correlation;
using Domain.Entities;

namespace Infrastructure.Messaging;

public sealed class ProcessamentoEventFactory : IProcessamentoEventFactory
{
    public OutboxMessage CancelamentoSolicitado(Processamento processamento, DateTimeOffset requestedAt) =>
        CreateCancelamento(processamento, requestedAt);

    public OutboxMessage Iniciado(Processamento processamento, DateTimeOffset occurredAt) =>
        CreateStatus(processamento, ProcessamentoStatus.Iniciado, zipObjectKey: null, motivo: null, occurredAt);

    public OutboxMessage CriandoZip(Processamento processamento, DateTimeOffset occurredAt) =>
        CreateStatus(processamento, ProcessamentoStatus.CriandoZip, zipObjectKey: null, motivo: null, occurredAt);

    public OutboxMessage Sucesso(Processamento processamento, DateTimeOffset occurredAt) =>
        CreateStatus(processamento, ProcessamentoStatus.Sucesso, processamento.ZipObjectKey, motivo: null, occurredAt);

    public OutboxMessage Falha(Processamento processamento, string motivo, DateTimeOffset occurredAt) =>
        CreateStatus(processamento, ProcessamentoStatus.Falha, zipObjectKey: null, motivo, occurredAt);

    public OutboxMessage Cancelado(Processamento processamento, DateTimeOffset occurredAt) =>
        CreateStatus(processamento, ProcessamentoStatus.Cancelado, zipObjectKey: null, motivo: null, occurredAt);

    private static OutboxMessage CreateCancelamento(Processamento processamento, DateTimeOffset requestedAt)
    {
        var envelope = new EventEnvelope<CancelamentoSolicitadoData>
        {
            EventId = Guid.NewGuid(),
            Type = EventTypes.CancelamentoSolicitado,
            Version = EventVersions.Current,
            CorrelationId = ResolveCorrelationId(),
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

    private static OutboxMessage CreateStatus(
        Processamento processamento,
        ProcessamentoStatus status,
        string? zipObjectKey,
        string? motivo,
        DateTimeOffset occurredAt)
    {
        var envelope = new EventEnvelope<ProcessamentoVideoAtualizadoData>
        {
            EventId = Guid.NewGuid(),
            Type = EventTypes.ProcessamentoVideoAtualizado,
            Version = EventVersions.Current,
            CorrelationId = ResolveCorrelationId(),
            OccurredAt = occurredAt,
            Data = new ProcessamentoVideoAtualizadoData
            {
                VideoId = processamento.VideoId,
                UserId = processamento.UserId,
                Status = status,
                ZipObjectKey = zipObjectKey,
                Motivo = motivo
            }
        };

        return OutboxMessage.Create(
            envelope.EventId,
            envelope.Type,
            envelope.Version,
            envelope.OccurredAt,
            EventJson.Serialize(envelope));
    }

    private static string ResolveCorrelationId() =>
        CorrelationContext.Current ?? Guid.NewGuid().ToString("N");
}
