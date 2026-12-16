using Domain.Entities;

namespace Application.Abstractions.Messaging;

public interface IProcessamentoEventFactory
{
    OutboxMessage CancelamentoSolicitado(Processamento processamento, DateTimeOffset requestedAt);

    OutboxMessage Iniciado(Processamento processamento, DateTimeOffset occurredAt);

    OutboxMessage CriandoZip(Processamento processamento, DateTimeOffset occurredAt);

    OutboxMessage Sucesso(Processamento processamento, DateTimeOffset occurredAt);

    OutboxMessage Falha(Processamento processamento, string motivo, DateTimeOffset occurredAt);

    OutboxMessage Cancelado(Processamento processamento, DateTimeOffset occurredAt);
}
