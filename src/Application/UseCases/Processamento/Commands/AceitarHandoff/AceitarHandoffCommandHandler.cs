using Application.Abstractions.Persistence;
using Domain.Entities;
using MediatR;

namespace Application.UseCases.Processamento.Commands.AceitarHandoff;

public sealed class AceitarHandoffCommandHandler(
    IProcessamentoRepository processamentos,
    IInboxRepository inbox,
    IUnitOfWork unitOfWork)
    : IRequestHandler<AceitarHandoffCommand>
{
    public async Task Handle(AceitarHandoffCommand request, CancellationToken cancellationToken)
    {
        if (await inbox.ExistsAsync(request.EventId, cancellationToken))
        {
            return;
        }

        var existing = await processamentos.GetByVideoIdAsync(request.VideoId, cancellationToken);
        if (existing is null)
        {
            var entity = Domain.Entities.Processamento.Criar(
                request.VideoId,
                request.UserId,
                request.TotalFrames,
                request.SignedReadUrl,
                DateTimeOffset.UtcNow);
            await processamentos.AddAsync(entity, cancellationToken);
        }

        await inbox.AddAsync(InboxMessage.Create(request.EventId, DateTimeOffset.UtcNow), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
