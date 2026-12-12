using Domain.Entities;
using Domain.Enums;
using Infrastructure.Database;
using Infrastructure.Database.Repositories;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace UnitTests.Infrastructure;

public sealed class ProcessamentoClaimTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("processamento_claim_tests")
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
    public async Task ClaimNextAsync_SemCandidatos_RetornaNull()
    {
        await using var db = await CreateMigratedDbAsync();
        var repo = new ProcessamentoRepository(db);

        var claimed = await repo.ClaimNextAsync(
            "worker-a",
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow.AddMinutes(2));

        Assert.Null(claimed);
    }

    [Fact]
    public async Task ClaimNextAsync_ClaimESegundoWorkerBloqueado()
    {
        await using var db = await CreateMigratedDbAsync();
        var repo = new ProcessamentoRepository(db);
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(
            Guid.NewGuid(),
            Guid.NewGuid(),
            90,
            "https://signed.read",
            agora);
        await repo.AddAsync(entity);
        await db.SaveChangesAsync();

        var first = await repo.ClaimNextAsync("worker-a", agora, agora.AddMinutes(2));
        Assert.NotNull(first);
        Assert.Equal("worker-a", first.DonoDoLease);

        var second = await repo.ClaimNextAsync("worker-b", agora, agora.AddMinutes(2));
        Assert.Null(second);
    }

    [Fact]
    public async Task ClaimNextAsync_CancelamentoSolicitado_PermiteClaim()
    {
        await using var db = await CreateMigratedDbAsync();
        var repo = new ProcessamentoRepository(db);
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(
            Guid.NewGuid(),
            Guid.NewGuid(),
            90,
            "https://signed.read",
            agora);
        entity.SolicitarCancelamento(agora);
        await repo.AddAsync(entity);
        await db.SaveChangesAsync();

        var claimed = await repo.ClaimNextAsync("worker-a", agora, agora.AddMinutes(2));
        Assert.NotNull(claimed);
        Assert.Equal(StatusProcessamento.CancelamentoSolicitado, claimed.Status);
    }

    [Fact]
    public async Task ClaimNextAsync_LeaseExpirado_PermiteReclaim()
    {
        await using var db = await CreateMigratedDbAsync();
        var repo = new ProcessamentoRepository(db);
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(
            Guid.NewGuid(),
            Guid.NewGuid(),
            90,
            "https://signed.read",
            agora);
        Assert.True(entity.TentarClaimLease("worker-a", agora, agora.AddSeconds(5)));
        await repo.AddAsync(entity);
        await db.SaveChangesAsync();

        var depois = agora.AddMinutes(1);
        var claimed = await repo.ClaimNextAsync("worker-b", depois, depois.AddMinutes(2));
        Assert.NotNull(claimed);
        Assert.Equal("worker-b", claimed.DonoDoLease);
    }

    [Fact]
    public async Task RenovarLeaseAsync_DonoComLeaseAtivo_EstendeValidade()
    {
        await using var db = await CreateMigratedDbAsync();
        var repo = new ProcessamentoRepository(db);
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 90, "https://signed.read", agora);
        Assert.True(entity.TentarClaimLease("worker-a", agora, agora.AddSeconds(30)));
        await repo.AddAsync(entity);
        await db.SaveChangesAsync();

        var novoValidoAte = agora.AddMinutes(5);
        var renovado = await repo.RenovarLeaseAsync(entity.VideoId, "worker-a", agora, novoValidoAte);

        Assert.True(renovado);
        await using var leitura = await CreateMigratedDbAsync();
        var persistido = await leitura.Processamentos.AsNoTracking().SingleAsync(p => p.VideoId == entity.VideoId);
        Assert.Equal(novoValidoAte.ToUnixTimeMilliseconds(), persistido.ValidoAte!.Value.ToUnixTimeMilliseconds());
    }

    [Fact]
    public async Task RenovarLeaseAsync_OutroDono_RetornaFalso()
    {
        await using var db = await CreateMigratedDbAsync();
        var repo = new ProcessamentoRepository(db);
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 90, "https://signed.read", agora);
        Assert.True(entity.TentarClaimLease("worker-a", agora, agora.AddMinutes(2)));
        await repo.AddAsync(entity);
        await db.SaveChangesAsync();

        var renovado = await repo.RenovarLeaseAsync(entity.VideoId, "worker-b", agora, agora.AddMinutes(5));

        Assert.False(renovado);
    }

    [Fact]
    public async Task RenovarLeaseAsync_LeaseExpirado_RetornaFalso()
    {
        await using var db = await CreateMigratedDbAsync();
        var repo = new ProcessamentoRepository(db);
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 90, "https://signed.read", agora);
        Assert.True(entity.TentarClaimLease("worker-a", agora, agora.AddSeconds(5)));
        await repo.AddAsync(entity);
        await db.SaveChangesAsync();

        var renovado = await repo.RenovarLeaseAsync(
            entity.VideoId,
            "worker-a",
            agora.AddMinutes(1),
            agora.AddMinutes(5));

        Assert.False(renovado);
    }

    [Fact]
    public async Task RenovarLeaseAsync_Terminal_RetornaFalso()
    {
        await using var db = await CreateMigratedDbAsync();
        var repo = new ProcessamentoRepository(db);
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 90, "https://signed.read", agora);
        Assert.True(entity.TentarClaimLease("worker-a", agora, agora.AddMinutes(2)));
        entity.MarcarFalha("erro", agora);
        await repo.AddAsync(entity);
        await db.SaveChangesAsync();

        var renovado = await repo.RenovarLeaseAsync(entity.VideoId, "worker-a", agora, agora.AddMinutes(5));

        Assert.False(renovado);
    }

    [Fact]
    public async Task GetDonoDoLeaseAsync_RetornaDonoAtual()
    {
        await using var db = await CreateMigratedDbAsync();
        var repo = new ProcessamentoRepository(db);
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 90, "https://signed.read", agora);
        Assert.True(entity.TentarClaimLease("worker-a", agora, agora.AddMinutes(2)));
        await repo.AddAsync(entity);
        await db.SaveChangesAsync();

        var dono = await repo.GetDonoDoLeaseAsync(entity.VideoId);
        var inexistente = await repo.GetDonoDoLeaseAsync(Guid.NewGuid());

        Assert.Equal("worker-a", dono);
        Assert.Null(inexistente);
    }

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
