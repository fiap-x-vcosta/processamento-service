using Application.Abstractions.Messaging;
using Application.Abstractions.Persistence;
using Domain.Enums;
using Domain.Exceptions;
using MediatR;

namespace Application.UseCases.Processamento.Commands.SolicitarCancelamento;

public sealed class SolicitarCancelamentoCommandHandler(
    IProcessamentoRepository processamentos,
    IOutboxRepository outbox,
    IProcessamentoEventFactory eventFactory,
    IUnitOfWork unitOfWork)
    : IRequestHandler<SolicitarCancelamentoCommand>
{
    public async Task Handle(SolicitarCancelamentoCommand request, CancellationToken cancellationToken)
    {
        var entity = await processamentos.GetByVideoIdAsync(request.VideoId, cancellationToken)
            ?? throw new DomainNotFoundException("Processamento não encontrado.");

        if (entity.UserId != request.UserId)
        {
            throw new DomainNotFoundException("Processamento não encontrado.");
        }

        if (entity.Status is StatusProcessamento.CancelamentoSolicitado)
        {
            return;
        }

        var agora = DateTimeOffset.UtcNow;
        entity.SolicitarCancelamento(agora);
        await outbox.AddAsync(eventFactory.CancelamentoSolicitado(entity, agora), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
