using Domain.Entities;

namespace Application.Abstractions.Persistence;

public interface IProcessamentoRepository
{
    Task AddAsync(Processamento processamento, CancellationToken cancellationToken = default);

    Task<Processamento?> GetByVideoIdAsync(Guid videoId, CancellationToken cancellationToken = default);
}
