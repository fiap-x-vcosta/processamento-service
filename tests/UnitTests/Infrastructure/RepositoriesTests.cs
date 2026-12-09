using Domain.Entities;
using Domain.Enums;
using Infrastructure.Database;
using Infrastructure.Database.Repositories;
using Microsoft.EntityFrameworkCore;

namespace UnitTests.Infrastructure;

public sealed class RepositoriesTests
{
    [Fact]
    public async Task ProcessamentoRepository_PersisteELê()
    {
        await using var db = CreateDb();
        var repo = new ProcessamentoRepository(db);
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 120, "https://signed.read", DateTimeOffset.UtcNow);

        await repo.AddAsync(entity);
        await db.SaveChangesAsync();

        var loaded = await repo.GetByVideoIdAsync(entity.VideoId);
        Assert.NotNull(loaded);
        Assert.Equal(120, loaded.TotalFrames);
        Assert.Equal(StatusProcessamento.Enfileirado, await repo.GetStatusAsync(entity.VideoId));
    }

    [Fact]
    public async Task ProcessamentoRepository_GetStatusAsync_VideoInexistente_RetornaNull()
    {
        await using var db = CreateDb();
        var repo = new ProcessamentoRepository(db);

        Assert.Null(await repo.GetStatusAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task OutboxRepository_ListaNaoPublicados()
    {
        await using var db = CreateDb();
        var repo = new OutboxRepository(db);
        var message = OutboxMessage.Create(
            Guid.NewGuid(),
            "cancelamento-solicitado",
            1,
            DateTimeOffset.UtcNow,
            "{}");

        await repo.AddAsync(message);
        await db.SaveChangesAsync();

        var list = await repo.ListUnpublishedAsync(10);
        Assert.Single(list);
    }

    [Fact]
    public async Task InboxRepository_ExistsEAdd()
    {
        await using var db = CreateDb();
        var repo = new InboxRepository(db);
        var eventId = Guid.NewGuid();

        Assert.False(await repo.ExistsAsync(eventId));
        await repo.AddAsync(InboxMessage.Create(eventId, DateTimeOffset.UtcNow));
        await db.SaveChangesAsync();
        Assert.True(await repo.ExistsAsync(eventId));
    }

    [Fact]
    public async Task UnitOfWork_SaveChanges()
    {
        await using var db = CreateDb();
        var uow = new UnitOfWork(db);
        db.Processamentos.Add(Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 10, "https://signed.read", DateTimeOffset.UtcNow));
        await uow.SaveChangesAsync();
        Assert.Equal(1, await db.Processamentos.CountAsync());
    }

    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new AppDbContext(options);
    }
}
