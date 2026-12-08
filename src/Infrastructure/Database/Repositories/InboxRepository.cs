using Application.Abstractions.Persistence;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Database.Repositories;

public sealed class InboxRepository(AppDbContext db) : IInboxRepository
{
    public Task<bool> ExistsAsync(Guid eventId, CancellationToken cancellationToken = default) =>
        db.InboxMessages.AnyAsync(i => i.EventId == eventId, cancellationToken);

    public Task AddAsync(InboxMessage message, CancellationToken cancellationToken = default)
    {
        db.InboxMessages.Add(message);
        return Task.CompletedTask;
    }
}
