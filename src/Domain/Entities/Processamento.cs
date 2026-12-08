using Domain.Enums;
using Domain.Exceptions;
using Domain.Services;

namespace Domain.Entities;

public sealed class Processamento
{
    public const int NenhumFrameConfirmado = -1;

    public Guid VideoId { get; private set; }

    public Guid UserId { get; private set; }

    public StatusProcessamento Status { get; private set; }

    public int? TotalFramesEstimado { get; private set; }

    public int UltimoFrameConfirmado { get; private set; }

    public int Tentativas { get; private set; }

    public string? LeaseOwner { get; private set; }

    public DateTimeOffset? LeaseUntil { get; private set; }

    public string? MotivoFalha { get; private set; }

    public bool IniciadoPublicado { get; private set; }

    public DateTimeOffset CriadoEm { get; private set; }

    public DateTimeOffset AtualizadoEm { get; private set; }

    public string ZipObjectKey => MidiaObjectKeys.Zip(VideoId);

    public int FramesConfirmados =>
        UltimoFrameConfirmado < 0 ? 0 : UltimoFrameConfirmado + 1;

    private Processamento()
    {
    }

    public static Processamento Criar(Guid videoId, Guid userId, DateTimeOffset agora)
    {
        if (videoId == Guid.Empty)
        {
            throw new ArgumentException("VideoId inválido.", nameof(videoId));
        }

        if (userId == Guid.Empty)
        {
            throw new ArgumentException("UserId inválido.", nameof(userId));
        }

        return new Processamento
        {
            VideoId = videoId,
            UserId = userId,
            Status = StatusProcessamento.Enfileirado,
            TotalFramesEstimado = null,
            UltimoFrameConfirmado = NenhumFrameConfirmado,
            Tentativas = 0,
            LeaseOwner = null,
            LeaseUntil = null,
            MotivoFalha = null,
            IniciadoPublicado = false,
            CriadoEm = agora,
            AtualizadoEm = agora
        };
    }

    public string FrameObjectKey(int indice) => MidiaObjectKeys.Frame(VideoId, indice);

    public bool EstaTerminal() =>
        Status is StatusProcessamento.Sucesso
            or StatusProcessamento.Falha
            or StatusProcessamento.Cancelado;

    public bool LeaseAtivo(DateTimeOffset agora) =>
        LeaseOwner is not null
        && LeaseUntil is not null
        && LeaseUntil > agora;

    public bool PodeClaimLease(string owner, DateTimeOffset agora)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);

        if (EstaTerminal())
        {
            return false;
        }

        if (Status is StatusProcessamento.CancelamentoSolicitado)
        {
            return false;
        }

        if (!LeaseAtivo(agora))
        {
            return true;
        }

        return string.Equals(LeaseOwner, owner, StringComparison.Ordinal);
    }

    public bool TentarClaimLease(string owner, DateTimeOffset agora, DateTimeOffset until)
    {
        if (!PodeClaimLease(owner, agora))
        {
            return false;
        }

        if (until <= agora)
        {
            throw new ArgumentException("LeaseUntil deve ser posterior a agora.", nameof(until));
        }

        LeaseOwner = owner;
        LeaseUntil = until;
        AtualizadoEm = agora;
        return true;
    }

    public void RenovarLease(string owner, DateTimeOffset agora, DateTimeOffset until)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        EnsureNaoTerminal();

        if (!string.Equals(LeaseOwner, owner, StringComparison.Ordinal))
        {
            throw new BusinessRuleException("Lease pertence a outro worker.");
        }

        if (!LeaseAtivo(agora))
        {
            throw new BusinessRuleException("Lease expirado.");
        }

        if (until <= agora)
        {
            throw new ArgumentException("LeaseUntil deve ser posterior a agora.", nameof(until));
        }

        LeaseUntil = until;
        AtualizadoEm = agora;
    }

    public void LiberarLease(DateTimeOffset agora)
    {
        LeaseOwner = null;
        LeaseUntil = null;
        AtualizadoEm = agora;
    }

    public void DefinirTotalFramesEstimado(int total, DateTimeOffset agora)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(total);
        EnsureNaoTerminal();
        TotalFramesEstimado = total;
        AtualizadoEm = agora;
    }

    public void MarcarProcessando(DateTimeOffset agora)
    {
        EnsureStatus(StatusProcessamento.Enfileirado, StatusProcessamento.Processando);
        Status = StatusProcessamento.Processando;
        MotivoFalha = null;
        AtualizadoEm = agora;
    }

    public void ConfirmarFrame(int indice, DateTimeOffset agora)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(indice);
        EnsureNaoTerminal();
        EnsureStatus(
            StatusProcessamento.Processando,
            StatusProcessamento.CancelamentoSolicitado);

        var esperado = UltimoFrameConfirmado + 1;
        if (indice != esperado)
        {
            throw new BusinessRuleException(
                $"Frame esperado {esperado}, recebido {indice}.");
        }

        UltimoFrameConfirmado = indice;
        AtualizadoEm = agora;
    }

    public void MarcarIniciadoPublicado(DateTimeOffset agora)
    {
        if (UltimoFrameConfirmado < 0)
        {
            throw new BusinessRuleException(
                "iniciado exige ao menos um frame confirmado no frio.");
        }

        EnsureStatus(StatusProcessamento.Processando, StatusProcessamento.CancelamentoSolicitado);
        IniciadoPublicado = true;
        AtualizadoEm = agora;
    }

    public void SolicitarCancelamento(DateTimeOffset agora)
    {
        EnsureStatus(StatusProcessamento.Enfileirado, StatusProcessamento.Processando);
        Status = StatusProcessamento.CancelamentoSolicitado;
        AtualizadoEm = agora;
    }

    public void MarcarSucesso(DateTimeOffset agora)
    {
        EnsureStatus(StatusProcessamento.Processando, StatusProcessamento.CancelamentoSolicitado);

        if (TotalFramesEstimado is null || FramesConfirmados < TotalFramesEstimado.Value)
        {
            throw new BusinessRuleException("Sucesso exige todos os frames confirmados.");
        }

        Status = StatusProcessamento.Sucesso;
        MotivoFalha = null;
        LiberarLease(agora);
        AtualizadoEm = agora;
    }

    public void MarcarFalha(string motivo, DateTimeOffset agora)
    {
        EnsureMotivo(motivo);
        EnsureStatus(
            StatusProcessamento.Enfileirado,
            StatusProcessamento.Processando,
            StatusProcessamento.CancelamentoSolicitado);
        Status = StatusProcessamento.Falha;
        MotivoFalha = motivo;
        LiberarLease(agora);
        AtualizadoEm = agora;
    }

    public void MarcarCancelado(DateTimeOffset agora)
    {
        EnsureStatus(
            StatusProcessamento.Enfileirado,
            StatusProcessamento.Processando,
            StatusProcessamento.CancelamentoSolicitado);
        Status = StatusProcessamento.Cancelado;
        MotivoFalha = null;
        LiberarLease(agora);
        AtualizadoEm = agora;
    }

    public void IncrementarTentativa(DateTimeOffset agora)
    {
        EnsureNaoTerminal();
        Tentativas++;
        AtualizadoEm = agora;
    }

    private void EnsureNaoTerminal()
    {
        if (EstaTerminal())
        {
            throw new BusinessRuleException(
                $"Processamento já terminal em '{Status}'.");
        }
    }

    private void EnsureStatus(params StatusProcessamento[] allowed)
    {
        if (Array.IndexOf(allowed, Status) < 0)
        {
            throw new BusinessRuleException(
                $"Transição inválida a partir de '{Status}'.");
        }
    }

    private static void EnsureMotivo(string motivo)
    {
        if (string.IsNullOrWhiteSpace(motivo))
        {
            throw new ArgumentException("Motivo inválido.", nameof(motivo));
        }
    }
}
