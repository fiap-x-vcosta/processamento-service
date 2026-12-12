using Domain.Entities;
using Infrastructure.Database;
using Infrastructure.Database.Repositories;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace UnitTests.Infrastructure;

public sealed class OutboxRepositoryTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("processamento_outbox_tests")
        .WithUsername("postgres")
        .WithPassword("postgres")
        .Build();

    public async Task InitializeAsync()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DOCKER_HOST"))
            && File.Exists("/var/run/docker.sock"))
        {
            Environment.SetEnvironmentVariable("DOCKER_HOST", "unix:///var/run/docker.sock");
        }

        await _postgres.StartAsync();
    }

    public async Task DisposeAsync() => await _postgres.DisposeAsync();

    [Fact]
    public async Task ListUnpublishedAsync_RetornaSomenteNaoPublicadosEmOrdem()
    {
        await using var db = await CreateMigratedDbAsync();
        var repo = new OutboxRepository(db);
        var uow = new UnitOfWork(db);
        var agora = DateTimeOffset.UtcNow;
        var primeira = NewMessage(agora);
        var segunda = NewMessage(agora.AddSeconds(1));
        var publicada = NewMessage(agora.AddSeconds(2));
        publicada.MarkPublished(agora);
        await repo.AddAsync(segunda);
        await repo.AddAsync(primeira);
        await repo.AddAsync(publicada);
        await uow.SaveChangesAsync();

        await using var tx = await uow.BeginTransactionAsync();
        var lista = await repo.ListUnpublishedAsync(10);
        await tx.CommitAsync();

        Assert.Equal([primeira.Id, segunda.Id], lista.Select(m => m.Id).ToArray());
    }

    [Fact]
    public async Task ListUnpublishedAsync_RespeitaLimite()
    {
        await using var db = await CreateMigratedDbAsync();
        var repo = new OutboxRepository(db);
        var uow = new UnitOfWork(db);
        var agora = DateTimeOffset.UtcNow;
        await repo.AddAsync(NewMessage(agora));
        await repo.AddAsync(NewMessage(agora.AddSeconds(1)));
        await uow.SaveChangesAsync();

        await using var tx = await uow.BeginTransactionAsync();
        var lista = await repo.ListUnpublishedAsync(1);
        await tx.CommitAsync();

        Assert.Single(lista);
    }

    [Fact]
    public async Task ListUnpublishedAsync_SegundoRelayNaoVeMensagensTravadasPeloPrimeiro()
    {
        await using var primeiroDb = await CreateMigratedDbAsync();
        await using var segundoDb = await CreateMigratedDbAsync();
        var primeiroRepo = new OutboxRepository(primeiroDb);
        var segundoRepo = new OutboxRepository(segundoDb);
        var primeiroUow = new UnitOfWork(primeiroDb);
        var segundoUow = new UnitOfWork(segundoDb);
        var mensagem = NewMessage(DateTimeOffset.UtcNow);
        await primeiroRepo.AddAsync(mensagem);
        await primeiroUow.SaveChangesAsync();

        await using var primeiroTx = await primeiroUow.BeginTransactionAsync();
        var primeiro = await primeiroRepo.ListUnpublishedAsync(10);
        await using var segundoTx = await segundoUow.BeginTransactionAsync();
        var segundo = await segundoRepo.ListUnpublishedAsync(10);

        Assert.Single(primeiro);
        Assert.Empty(segundo);

        primeiro[0].MarkPublished(DateTimeOffset.UtcNow);
        await primeiroUow.SaveChangesAsync();
        await primeiroTx.CommitAsync();
        await segundoTx.CommitAsync();

        await using var terceiroDb = await CreateMigratedDbAsync();
        await using var terceiroTx = await new UnitOfWork(terceiroDb).BeginTransactionAsync();
        Assert.Empty(await new OutboxRepository(terceiroDb).ListUnpublishedAsync(10));
    }

    [Fact]
    public async Task BeginTransactionAsync_SemCommit_DescartaAlteracoes()
    {
        await using var db = await CreateMigratedDbAsync();
        var repo = new OutboxRepository(db);
        var uow = new UnitOfWork(db);
        var mensagem = NewMessage(DateTimeOffset.UtcNow);
        await repo.AddAsync(mensagem);
        await uow.SaveChangesAsync();

        await using (var tx = await uow.BeginTransactionAsync())
        {
            var lista = await repo.ListUnpublishedAsync(10);
            lista[0].MarkPublished(DateTimeOffset.UtcNow);
            await uow.SaveChangesAsync();
        }

        await using var verificacaoDb = await CreateMigratedDbAsync();
        await using var verificacaoTx = await new UnitOfWork(verificacaoDb).BeginTransactionAsync();
        Assert.Single(await new OutboxRepository(verificacaoDb).ListUnpublishedAsync(10));
    }

    private static OutboxMessage NewMessage(DateTimeOffset occurredAt) =>
        OutboxMessage.Create(Guid.NewGuid(), "processamento-video-atualizado", 1, occurredAt, "{}");

    private async Task<AppDbContext> CreateMigratedDbAsync()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_postgres.GetConnectionString())
            .Options;
        var db = new AppDbContext(options);
        await db.Database.MigrateAsync();
        return db;
    }
}
