using Domain.Entities;
using Domain.Enums;
using Infrastructure.Database;
using Infrastructure.Database.Repositories;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace UnitTests.Infrastructure;

public sealed class ProcessamentoStatusTransitionTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("processamento_status_tests")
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
    public async Task TryMarcarSucesso_CancelamentoSolicitado_NaoSobrescreve()
    {
        await using var db = await CreateMigratedDbAsync();
        var repo = new ProcessamentoRepository(db);
        var agora = DateTimeOffset.UtcNow;
        var entity = CriarCompleto(agora);
        entity.MarcarCriandoZip(agora);
        entity.SolicitarCancelamento(agora);
        await repo.AddAsync(entity);
        await db.SaveChangesAsync();

        var ok = await repo.TryMarcarSucessoSeCriandoZipAsync(entity.VideoId, agora.AddSeconds(1));

        Assert.False(ok);
        Assert.Equal(
            StatusProcessamento.CancelamentoSolicitado,
            await repo.GetStatusAsync(entity.VideoId));
    }

    [Fact]
    public async Task TryMarcarCancelado_Sucesso_NaoSobrescreve()
    {
        await using var db = await CreateMigratedDbAsync();
        var repo = new ProcessamentoRepository(db);
        var agora = DateTimeOffset.UtcNow;
        var entity = CriarCompleto(agora);
        entity.MarcarCriandoZip(agora);
        entity.MarcarSucesso(agora);
        await repo.AddAsync(entity);
        await db.SaveChangesAsync();

        var ok = await repo.TryMarcarCanceladoSeNaoTerminalAsync(entity.VideoId, agora.AddSeconds(1));

        Assert.False(ok);
        Assert.Equal(StatusProcessamento.Sucesso, await repo.GetStatusAsync(entity.VideoId));
    }

    [Fact]
    public async Task TryMarcarFalha_Cancelado_NaoSobrescreve()
    {
        await using var db = await CreateMigratedDbAsync();
        var repo = new ProcessamentoRepository(db);
        var agora = DateTimeOffset.UtcNow;
        var entity = CriarCompleto(agora);
        entity.MarcarCancelado(agora);
        await repo.AddAsync(entity);
        await db.SaveChangesAsync();

        var ok = await repo.TryMarcarFalhaSeNaoTerminalAsync(
            entity.VideoId,
            "erro",
            agora.AddSeconds(1));

        Assert.False(ok);
        Assert.Equal(StatusProcessamento.Cancelado, await repo.GetStatusAsync(entity.VideoId));
    }

    [Fact]
    public async Task TrySolicitarCancelamento_Sucesso_NaoSobrescreve()
    {
        await using var db = await CreateMigratedDbAsync();
        var repo = new ProcessamentoRepository(db);
        var agora = DateTimeOffset.UtcNow;
        var entity = CriarCompleto(agora);
        entity.MarcarCriandoZip(agora);
        entity.MarcarSucesso(agora);
        await repo.AddAsync(entity);
        await db.SaveChangesAsync();

        var ok = await repo.TrySolicitarCancelamentoSeAtivoAsync(entity.VideoId, agora.AddSeconds(1));

        Assert.False(ok);
        Assert.Equal(StatusProcessamento.Sucesso, await repo.GetStatusAsync(entity.VideoId));
    }

    [Fact]
    public async Task TryMarcarCriandoZip_CancelamentoSolicitado_NaoSobrescreve()
    {
        await using var db = await CreateMigratedDbAsync();
        var repo = new ProcessamentoRepository(db);
        var agora = DateTimeOffset.UtcNow;
        var entity = CriarCompleto(agora);
        entity.SolicitarCancelamento(agora);
        await repo.AddAsync(entity);
        await db.SaveChangesAsync();

        var ok = await repo.TryMarcarCriandoZipSeExtraindoFramesAsync(entity.VideoId, agora.AddSeconds(1));

        Assert.False(ok);
        Assert.Equal(
            StatusProcessamento.CancelamentoSolicitado,
            await repo.GetStatusAsync(entity.VideoId));
    }

    [Fact]
    public async Task TryMarcarSucesso_CriandoZip_MarcaEDetachNaoReverte()
    {
        await using var db = await CreateMigratedDbAsync();
        var repo = new ProcessamentoRepository(db);
        var agora = DateTimeOffset.UtcNow;
        var entity = CriarCompleto(agora);
        entity.MarcarCriandoZip(agora);
        await repo.AddAsync(entity);
        await db.SaveChangesAsync();

        var tracked = await repo.GetByVideoIdAsync(entity.VideoId);
        Assert.NotNull(tracked);

        var ok = await repo.TryMarcarSucessoSeCriandoZipAsync(entity.VideoId, agora.AddSeconds(1));
        Assert.True(ok);

        tracked.MarcarCancelado(agora.AddSeconds(2));
        await db.SaveChangesAsync();

        Assert.Equal(StatusProcessamento.Sucesso, await repo.GetStatusAsync(entity.VideoId));
    }

    [Fact]
    public async Task TryMarcarCancelado_CancelamentoSolicitado_Marca()
    {
        await using var db = await CreateMigratedDbAsync();
        var repo = new ProcessamentoRepository(db);
        var agora = DateTimeOffset.UtcNow;
        var entity = CriarCompleto(agora);
        entity.SolicitarCancelamento(agora);
        await repo.AddAsync(entity);
        await db.SaveChangesAsync();

        var ok = await repo.TryMarcarCanceladoSeNaoTerminalAsync(entity.VideoId, agora.AddSeconds(1));

        Assert.True(ok);
        Assert.Equal(StatusProcessamento.Cancelado, await repo.GetStatusAsync(entity.VideoId));
    }

    [Fact]
    public async Task TrySolicitarCancelamento_Enfileirado_Marca()
    {
        await using var db = await CreateMigratedDbAsync();
        var repo = new ProcessamentoRepository(db);
        var agora = DateTimeOffset.UtcNow;
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 30, "https://signed.read", agora);
        await repo.AddAsync(entity);
        await db.SaveChangesAsync();

        var ok = await repo.TrySolicitarCancelamentoSeAtivoAsync(entity.VideoId, agora.AddSeconds(1));

        Assert.True(ok);
        Assert.Equal(
            StatusProcessamento.CancelamentoSolicitado,
            await repo.GetStatusAsync(entity.VideoId));
    }

    [Fact]
    public async Task TryMarcarCriandoZip_ExtraindoFrames_Marca()
    {
        await using var db = await CreateMigratedDbAsync();
        var repo = new ProcessamentoRepository(db);
        var agora = DateTimeOffset.UtcNow;
        var entity = CriarCompleto(agora);
        await repo.AddAsync(entity);
        await db.SaveChangesAsync();

        var ok = await repo.TryMarcarCriandoZipSeExtraindoFramesAsync(entity.VideoId, agora.AddSeconds(1));

        Assert.True(ok);
        Assert.Equal(StatusProcessamento.CriandoZip, await repo.GetStatusAsync(entity.VideoId));
    }

    [Fact]
    public async Task TryMarcarFalha_Ativo_Marca()
    {
        await using var db = await CreateMigratedDbAsync();
        var repo = new ProcessamentoRepository(db);
        var agora = DateTimeOffset.UtcNow;
        var entity = CriarCompleto(agora);
        await repo.AddAsync(entity);
        await db.SaveChangesAsync();

        var ok = await repo.TryMarcarFalhaSeNaoTerminalAsync(
            entity.VideoId,
            "erro de teste",
            agora.AddSeconds(1));

        Assert.True(ok);
        Assert.Equal(StatusProcessamento.Falha, await repo.GetStatusAsync(entity.VideoId));
    }

    private static Processamento CriarCompleto(DateTimeOffset agora)
    {
        var entity = Processamento.Criar(
            Guid.NewGuid(),
            Guid.NewGuid(),
            30,
            "https://signed.read",
            agora,
            60,
            1_048_576);
        entity.ConfirmarFrameFonte(0, agora);
        return entity;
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
