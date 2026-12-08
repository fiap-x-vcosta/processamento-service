using Application.Abstractions.Persistence;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Database.Repositories;

public sealed class ProcessamentoRepository(AppDbContext db) : IProcessamentoRepository
{
    public Task AddAsync(Processamento processamento, CancellationToken cancellationToken = default)
    {
        db.Processamentos.Add(processamento);
        return Task.CompletedTask;
    }

    public Task<Processamento?> GetByVideoIdAsync(Guid videoId, CancellationToken cancellationToken = default) =>
        db.Processamentos.FirstOrDefaultAsync(p => p.VideoId == videoId, cancellationToken);
}
