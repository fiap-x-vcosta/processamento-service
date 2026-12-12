using Application.Abstractions.Persistence;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Database.Repositories;

public sealed class OutboxRepository(AppDbContext db) : IOutboxRepository
{
    public Task AddAsync(OutboxMessage message, CancellationToken cancellationToken = default)
    {
        db.OutboxMessages.Add(message);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<OutboxMessage>> ListUnpublishedAsync(
        int take,
        CancellationToken cancellationToken = default) =>
        await db.OutboxMessages
            .FromSqlRaw(
                """
                SELECT * FROM outbox
                WHERE "PublishedAt" IS NULL
                ORDER BY "OccurredAt"
                LIMIT {0}
                FOR UPDATE SKIP LOCKED
                """,
                take)
            .ToListAsync(cancellationToken);
}
