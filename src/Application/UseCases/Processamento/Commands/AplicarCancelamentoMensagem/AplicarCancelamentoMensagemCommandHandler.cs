using Application.Abstractions.Persistence;
using Domain.Entities;
using Domain.Enums;
using MediatR;

namespace Application.UseCases.Processamento.Commands.AplicarCancelamentoMensagem;

public sealed class AplicarCancelamentoMensagemCommandHandler(
    IProcessamentoRepository processamentos,
    IInboxRepository inbox,
    IUnitOfWork unitOfWork)
    : IRequestHandler<AplicarCancelamentoMensagemCommand>
{
    public async Task Handle(AplicarCancelamentoMensagemCommand request, CancellationToken cancellationToken)
    {
        if (await inbox.ExistsAsync(request.EventId, cancellationToken))
        {
            return;
        }

        var entity = await processamentos.GetByVideoIdAsync(request.VideoId, cancellationToken);
        if (entity is not null
            && entity.UserId == request.UserId
            && entity.Status is StatusProcessamento.Enfileirado or StatusProcessamento.Processando)
        {
            entity.SolicitarCancelamento(DateTimeOffset.UtcNow);
        }

        await inbox.AddAsync(InboxMessage.Create(request.EventId, DateTimeOffset.UtcNow), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
