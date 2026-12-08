using Domain.Entities;

namespace Application.Abstractions.Persistence;

public interface IInboxRepository
{
    Task<bool> ExistsAsync(Guid eventId, CancellationToken cancellationToken = default);

    Task AddAsync(InboxMessage message, CancellationToken cancellationToken = default);
}
