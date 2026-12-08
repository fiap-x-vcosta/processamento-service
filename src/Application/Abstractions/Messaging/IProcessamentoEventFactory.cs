using Domain.Entities;

namespace Application.Abstractions.Messaging;

public interface IProcessamentoEventFactory
{
    OutboxMessage CancelamentoSolicitado(Processamento processamento, DateTimeOffset requestedAt);
}
