using Application.Abstractions.Persistence;
using Application.Logging;
using Domain.Entities;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.UseCases.Processamento.Commands.AceitarHandoff;

public sealed class AceitarHandoffCommandHandler(
    IProcessamentoRepository processamentos,
    IInboxRepository inbox,
    IUnitOfWork unitOfWork,
    ILogger<AceitarHandoffCommandHandler> logger)
    : IRequestHandler<AceitarHandoffCommand>
{
    public async Task Handle(AceitarHandoffCommand request, CancellationToken cancellationToken)
    {
        if (await inbox.ExistsAsync(request.EventId, cancellationToken))
        {
            return;
        }

        var criado = false;
        var existing = await processamentos.GetByVideoIdAsync(request.VideoId, cancellationToken);
        if (existing is null)
        {
            var entity = Domain.Entities.Processamento.Criar(
                request.VideoId,
                request.UserId,
                request.TotalFrames,
                request.SignedReadUrl,
                DateTimeOffset.UtcNow,
                request.VideoDuracaoSegundos,
                request.VideoTamanhoBytes);
            await processamentos.AddAsync(entity, cancellationToken);
            criado = true;
        }

        await inbox.AddAsync(InboxMessage.Create(request.EventId, DateTimeOffset.UtcNow), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (criado)
        {
            using (DomainLogScope.Begin(logger, ObservabilityEventNames.HandoffAceito, request.VideoId))
            {
                logger.LogInformation("Handoff de processamento aceito");
            }
        }
    }
}
