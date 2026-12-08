using Domain.Entities;

namespace Application.Abstractions.Persistence;

public interface IOutboxRepository
{
    Task AddAsync(OutboxMessage message, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<OutboxMessage>> ListUnpublishedAsync(
        int take,
        CancellationToken cancellationToken = default);
}
