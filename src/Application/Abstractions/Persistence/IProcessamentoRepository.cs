using Domain.Entities;
using Domain.Enums;

namespace Application.Abstractions.Persistence;

public interface IProcessamentoRepository
{
    Task AddAsync(Processamento processamento, CancellationToken cancellationToken = default);

    Task<Processamento?> GetByVideoIdAsync(Guid videoId, CancellationToken cancellationToken = default);

    Task<StatusProcessamento?> GetStatusAsync(Guid videoId, CancellationToken cancellationToken = default);

    Task<string?> GetDonoDoLeaseAsync(Guid videoId, CancellationToken cancellationToken = default);

    Task<Processamento?> ClaimNextAsync(
        string dono,
        DateTimeOffset agora,
        DateTimeOffset validoAte,
        CancellationToken cancellationToken = default);

    Task<bool> RenovarLeaseAsync(
        Guid videoId,
        string dono,
        DateTimeOffset agora,
        DateTimeOffset validoAte,
        CancellationToken cancellationToken = default);

    Task<bool> TrySolicitarCancelamentoSeAtivoAsync(
        Guid videoId,
        DateTimeOffset agora,
        CancellationToken cancellationToken = default);

    Task<bool> TryMarcarCriandoZipSeExtraindoFramesAsync(
        Guid videoId,
        DateTimeOffset agora,
        CancellationToken cancellationToken = default);

    Task<bool> TryMarcarSucessoSeCriandoZipAsync(
        Guid videoId,
        DateTimeOffset agora,
        CancellationToken cancellationToken = default);

    Task<bool> TryMarcarCanceladoSeNaoTerminalAsync(
        Guid videoId,
        DateTimeOffset agora,
        CancellationToken cancellationToken = default);

    Task<bool> TryMarcarFalhaSeNaoTerminalAsync(
        Guid videoId,
        string motivo,
        DateTimeOffset agora,
        CancellationToken cancellationToken = default);
}
