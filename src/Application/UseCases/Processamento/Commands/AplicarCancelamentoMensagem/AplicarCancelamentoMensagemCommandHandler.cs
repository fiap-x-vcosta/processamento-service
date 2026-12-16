using Application.Abstractions.Persistence;
using Application.Logging;
using Domain.Entities;
using Domain.Enums;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.UseCases.Processamento.Commands.AplicarCancelamentoMensagem;

public sealed class AplicarCancelamentoMensagemCommandHandler(
    IProcessamentoRepository processamentos,
    IInboxRepository inbox,
    IUnitOfWork unitOfWork,
    ILogger<AplicarCancelamentoMensagemCommandHandler> logger)
    : IRequestHandler<AplicarCancelamentoMensagemCommand>
{
    public async Task Handle(AplicarCancelamentoMensagemCommand request, CancellationToken cancellationToken)
    {
        if (await inbox.ExistsAsync(request.EventId, cancellationToken))
        {
            return;
        }

        var aplicado = false;
        var entity = await processamentos.GetByVideoIdAsync(request.VideoId, cancellationToken);
        if (entity is not null
            && entity.UserId == request.UserId
            && entity.Status is StatusProcessamento.Enfileirado
                or StatusProcessamento.ExtraindoFrames
                or StatusProcessamento.CriandoZip)
        {
            entity.SolicitarCancelamento(DateTimeOffset.UtcNow);
            aplicado = true;
        }

        await inbox.AddAsync(InboxMessage.Create(request.EventId, DateTimeOffset.UtcNow), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (aplicado)
        {
            using (DomainLogScope.Begin(logger, ObservabilityEventNames.CancelamentoAceito, request.VideoId))
            {
                logger.LogInformation("Cancelamento de processamento aplicado");
            }
        }
    }
}
