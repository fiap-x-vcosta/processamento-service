using Application.Abstractions.Persistence;
using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Database.Repositories;

public sealed class ProcessamentoRepository(AppDbContext db) : IProcessamentoRepository
{
    private static readonly StatusProcessamento[] StatusAtivosParaCancelar =
    [
        StatusProcessamento.Enfileirado,
        StatusProcessamento.ExtraindoFrames,
        StatusProcessamento.CriandoZip
    ];

    private static readonly StatusProcessamento[] StatusNaoTerminais =
    [
        StatusProcessamento.Enfileirado,
        StatusProcessamento.ExtraindoFrames,
        StatusProcessamento.CriandoZip,
        StatusProcessamento.CancelamentoSolicitado
    ];

    public Task AddAsync(Processamento processamento, CancellationToken cancellationToken = default)
    {
        db.Processamentos.Add(processamento);
        return Task.CompletedTask;
    }

    public Task<Processamento?> GetByVideoIdAsync(Guid videoId, CancellationToken cancellationToken = default) =>
        db.Processamentos.FirstOrDefaultAsync(p => p.VideoId == videoId, cancellationToken);

    public async Task<StatusProcessamento?> GetStatusAsync(
        Guid videoId,
        CancellationToken cancellationToken = default)
    {
        var status = await db.Processamentos
            .AsNoTracking()
            .Where(p => p.VideoId == videoId)
            .Select(p => (StatusProcessamento?)p.Status)
            .FirstOrDefaultAsync(cancellationToken);
        return status;
    }

    public Task<string?> GetDonoDoLeaseAsync(Guid videoId, CancellationToken cancellationToken = default) =>
        db.Processamentos
            .AsNoTracking()
            .Where(p => p.VideoId == videoId)
            .Select(p => p.DonoDoLease)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<Processamento?> ClaimNextAsync(
        string dono,
        DateTimeOffset agora,
        DateTimeOffset validoAte,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dono);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        var entity = await db.Processamentos
            .FromSqlRaw(
                """
                SELECT * FROM processamentos
                WHERE "Status" IN ({0}, {1}, {2}, {3})
                  AND ("DonoDoLease" IS NULL OR "ValidoAte" IS NULL OR "ValidoAte" < {4} OR "DonoDoLease" = {5})
                ORDER BY "CriadoEm"
                FOR UPDATE SKIP LOCKED
                LIMIT 1
                """,
                (short)StatusProcessamento.Enfileirado,
                (short)StatusProcessamento.ExtraindoFrames,
                (short)StatusProcessamento.CriandoZip,
                (short)StatusProcessamento.CancelamentoSolicitado,
                agora,
                dono)
            .FirstOrDefaultAsync(cancellationToken);

        if (entity is null || !entity.TentarClaimLease(dono, agora, validoAte))
        {
            await tx.CommitAsync(cancellationToken);
            return null;
        }

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return entity;
    }

    public async Task<bool> RenovarLeaseAsync(
        Guid videoId,
        string dono,
        DateTimeOffset agora,
        DateTimeOffset validoAte,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dono);

        var atualizados = await db.Processamentos
            .Where(p => p.VideoId == videoId
                && p.DonoDoLease == dono
                && p.ValidoAte != null
                && p.ValidoAte > agora
                && p.Status != StatusProcessamento.Sucesso
                && p.Status != StatusProcessamento.Falha
                && p.Status != StatusProcessamento.Cancelado)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(p => p.ValidoAte, validoAte)
                    .SetProperty(p => p.AtualizadoEm, agora),
                cancellationToken);
        return atualizados > 0;
    }

    public async Task<bool> TrySolicitarCancelamentoSeAtivoAsync(
        Guid videoId,
        DateTimeOffset agora,
        CancellationToken cancellationToken = default)
    {
        var atualizados = await db.Processamentos
            .Where(p => p.VideoId == videoId && StatusAtivosParaCancelar.Contains(p.Status))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(p => p.Status, StatusProcessamento.CancelamentoSolicitado)
                    .SetProperty(p => p.AtualizadoEm, agora),
                cancellationToken);

        if (atualizados > 0)
        {
            DetachLocal(videoId);
        }

        return atualizados > 0;
    }

    public async Task<bool> TryMarcarCriandoZipSeExtraindoFramesAsync(
        Guid videoId,
        DateTimeOffset agora,
        CancellationToken cancellationToken = default)
    {
        var atualizados = await db.Processamentos
            .Where(p => p.VideoId == videoId && p.Status == StatusProcessamento.ExtraindoFrames)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(p => p.Status, StatusProcessamento.CriandoZip)
                    .SetProperty(p => p.MotivoFalha, (string?)null)
                    .SetProperty(p => p.AtualizadoEm, agora),
                cancellationToken);

        if (atualizados > 0)
        {
            DetachLocal(videoId);
        }

        return atualizados > 0;
    }

    public async Task<bool> TryMarcarSucessoSeCriandoZipAsync(
        Guid videoId,
        DateTimeOffset agora,
        CancellationToken cancellationToken = default)
    {
        var atualizados = await db.Processamentos
            .Where(p => p.VideoId == videoId && p.Status == StatusProcessamento.CriandoZip)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(p => p.Status, StatusProcessamento.Sucesso)
                    .SetProperty(p => p.MotivoFalha, (string?)null)
                    .SetProperty(p => p.SignedReadUrl, (string?)null)
                    .SetProperty(p => p.DonoDoLease, (string?)null)
                    .SetProperty(p => p.ValidoAte, (DateTimeOffset?)null)
                    .SetProperty(p => p.AtualizadoEm, agora),
                cancellationToken);

        if (atualizados > 0)
        {
            DetachLocal(videoId);
        }

        return atualizados > 0;
    }

    public async Task<bool> TryMarcarCanceladoSeNaoTerminalAsync(
        Guid videoId,
        DateTimeOffset agora,
        CancellationToken cancellationToken = default)
    {
        var atualizados = await db.Processamentos
            .Where(p => p.VideoId == videoId && StatusNaoTerminais.Contains(p.Status))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(p => p.Status, StatusProcessamento.Cancelado)
                    .SetProperty(p => p.MotivoFalha, (string?)null)
                    .SetProperty(p => p.SignedReadUrl, (string?)null)
                    .SetProperty(p => p.DonoDoLease, (string?)null)
                    .SetProperty(p => p.ValidoAte, (DateTimeOffset?)null)
                    .SetProperty(p => p.AtualizadoEm, agora),
                cancellationToken);

        if (atualizados > 0)
        {
            DetachLocal(videoId);
        }

        return atualizados > 0;
    }

    public async Task<bool> TryMarcarFalhaSeNaoTerminalAsync(
        Guid videoId,
        string motivo,
        DateTimeOffset agora,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(motivo);

        var atualizados = await db.Processamentos
            .Where(p => p.VideoId == videoId && StatusNaoTerminais.Contains(p.Status))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(p => p.Status, StatusProcessamento.Falha)
                    .SetProperty(p => p.MotivoFalha, motivo)
                    .SetProperty(p => p.SignedReadUrl, (string?)null)
                    .SetProperty(p => p.DonoDoLease, (string?)null)
                    .SetProperty(p => p.ValidoAte, (DateTimeOffset?)null)
                    .SetProperty(p => p.AtualizadoEm, agora),
                cancellationToken);

        if (atualizados > 0)
        {
            DetachLocal(videoId);
        }

        return atualizados > 0;
    }

    private void DetachLocal(Guid videoId)
    {
        var tracked = db.Processamentos.Local.FirstOrDefault(p => p.VideoId == videoId);
        if (tracked is not null)
        {
            db.Entry(tracked).State = EntityState.Detached;
        }
    }
}
