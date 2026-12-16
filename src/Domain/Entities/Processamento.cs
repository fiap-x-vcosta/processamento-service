using Domain.Enums;
using Domain.Exceptions;
using Domain.Services;

namespace Domain.Entities;

public sealed class Processamento
{
    public const int NenhumFrameProcessado = -1;

    public const int FramesPorAmostra = 30;

    private const double BytesPorMb = 1_048_576d;

    public Guid VideoId { get; private set; }

    public Guid UserId { get; private set; }

    public StatusProcessamento Status { get; private set; }

    public int TotalFrames { get; private set; }

    public int UltimoFrameProcessado { get; private set; }

    public int Tentativas { get; private set; }

    public string? DonoDoLease { get; private set; }

    public DateTimeOffset? ValidoAte { get; private set; }

    public string? MotivoFalha { get; private set; }

    public string? SignedReadUrl { get; private set; }

    public double? VideoDuracaoSegundos { get; private set; }

    public long? VideoTamanhoBytes { get; private set; }

    public DateTimeOffset CriadoEm { get; private set; }

    public DateTimeOffset AtualizadoEm { get; private set; }

    public string ZipObjectKey => MidiaObjectKeys.Zip(VideoId);

    public int ProximoFrameFonte =>
        UltimoFrameProcessado < 0
            ? 0
            : UltimoFrameProcessado + FramesPorAmostra;

    public bool ExtracaoCompleta =>
        UltimoFrameProcessado >= 0 && ProximoFrameFonte >= TotalFrames;

    public int ProgressoPercentual
    {
        get
        {
            if (TotalFrames <= 0 || UltimoFrameProcessado < 0)
            {
                return 0;
            }

            var feito = UltimoFrameProcessado + 1;
            var pct = feito * 100L / TotalFrames;
            return pct >= 100 || ExtracaoCompleta ? 100 : (int)pct;
        }
    }

    private Processamento()
    {
    }

    public static Processamento Criar(
        Guid videoId,
        Guid userId,
        int totalFrames,
        string signedReadUrl,
        DateTimeOffset agora,
        double? videoDuracaoSegundos = null,
        long? videoTamanhoBytes = null)
    {
        if (videoId == Guid.Empty)
        {
            throw new ArgumentException("VideoId inválido.", nameof(videoId));
        }

        if (userId == Guid.Empty)
        {
            throw new ArgumentException("UserId inválido.", nameof(userId));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(totalFrames);
        ArgumentException.ThrowIfNullOrWhiteSpace(signedReadUrl);

        return new Processamento
        {
            VideoId = videoId,
            UserId = userId,
            Status = StatusProcessamento.Enfileirado,
            TotalFrames = totalFrames,
            UltimoFrameProcessado = NenhumFrameProcessado,
            Tentativas = 0,
            DonoDoLease = null,
            ValidoAte = null,
            MotivoFalha = null,
            SignedReadUrl = signedReadUrl,
            VideoDuracaoSegundos = videoDuracaoSegundos is > 0 ? videoDuracaoSegundos : null,
            VideoTamanhoBytes = videoTamanhoBytes is > 0 ? videoTamanhoBytes : null,
            CriadoEm = agora,
            AtualizadoEm = agora
        };
    }

    public double? RazaoPorDuracaoVideo(double duracaoJobSegundos) =>
        VideoDuracaoSegundos is { } duracao
            ? Math.Round(duracaoJobSegundos / duracao, 4)
            : null;

    public double? SegundosPorMb(double duracaoJobSegundos) =>
        VideoTamanhoBytes is { } bytes
            ? Math.Round(duracaoJobSegundos / (bytes / BytesPorMb), 4)
            : null;

    public void LimparSignedReadUrl(DateTimeOffset agora)
    {
        SignedReadUrl = null;
        AtualizadoEm = agora;
    }

    public string FrameObjectKey(int indiceFonte) => MidiaObjectKeys.Frame(VideoId, indiceFonte);

    public bool EstaTerminal() =>
        Status is StatusProcessamento.Sucesso
            or StatusProcessamento.Falha
            or StatusProcessamento.Cancelado;

    public bool LeaseAtivo(DateTimeOffset agora) =>
        DonoDoLease is not null
        && ValidoAte is not null
        && ValidoAte > agora;

    public bool PodeClaimLease(string dono, DateTimeOffset agora)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dono);

        if (EstaTerminal())
        {
            return false;
        }

        if (!LeaseAtivo(agora))
        {
            return true;
        }

        return string.Equals(DonoDoLease, dono, StringComparison.Ordinal);
    }

    public bool TentarClaimLease(string dono, DateTimeOffset agora, DateTimeOffset validoAte)
    {
        if (!PodeClaimLease(dono, agora))
        {
            return false;
        }

        if (validoAte <= agora)
        {
            throw new ArgumentException("ValidoAte deve ser posterior a agora.", nameof(validoAte));
        }

        DonoDoLease = dono;
        ValidoAte = validoAte;
        AtualizadoEm = agora;
        return true;
    }

    public void RenovarLease(string dono, DateTimeOffset agora, DateTimeOffset validoAte)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dono);
        EnsureNaoTerminal();

        if (!string.Equals(DonoDoLease, dono, StringComparison.Ordinal))
        {
            throw new BusinessRuleException("Lease pertence a outro worker.");
        }

        if (!LeaseAtivo(agora))
        {
            throw new BusinessRuleException("Lease expirado.");
        }

        if (validoAte <= agora)
        {
            throw new ArgumentException("ValidoAte deve ser posterior a agora.", nameof(validoAte));
        }

        ValidoAte = validoAte;
        AtualizadoEm = agora;
    }

    public void LiberarLease(DateTimeOffset agora)
    {
        DonoDoLease = null;
        ValidoAte = null;
        AtualizadoEm = agora;
    }

    public void ConfirmarFrameFonte(int indiceFonte, DateTimeOffset agora)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(indiceFonte);
        EnsureNaoTerminal();

        if (indiceFonte >= TotalFrames)
        {
            throw new BusinessRuleException(
                $"Índice {indiceFonte} fora de TotalFrames ({TotalFrames}).");
        }

        var esperado = ProximoFrameFonte;
        if (indiceFonte != esperado)
        {
            throw new BusinessRuleException(
                $"Frame fonte esperado {esperado}, recebido {indiceFonte}.");
        }

        if (Status is StatusProcessamento.Enfileirado)
        {
            if (indiceFonte != 0)
            {
                throw new BusinessRuleException(
                    "O primeiro frame processado deve ser o índice 0 da fonte.");
            }

            Status = StatusProcessamento.ExtraindoFrames;
            MotivoFalha = null;
        }
        else
        {
            EnsureStatus(
                StatusProcessamento.ExtraindoFrames,
                StatusProcessamento.CancelamentoSolicitado);
        }

        UltimoFrameProcessado = indiceFonte;
        AtualizadoEm = agora;
    }

    public void SolicitarCancelamento(DateTimeOffset agora)
    {
        EnsureStatus(
            StatusProcessamento.Enfileirado,
            StatusProcessamento.ExtraindoFrames,
            StatusProcessamento.CriandoZip);
        Status = StatusProcessamento.CancelamentoSolicitado;
        AtualizadoEm = agora;
    }

    public void MarcarCriandoZip(DateTimeOffset agora)
    {
        if (Status is StatusProcessamento.CriandoZip)
        {
            return;
        }

        EnsureStatus(StatusProcessamento.ExtraindoFrames);

        if (!ExtracaoCompleta)
        {
            throw new BusinessRuleException("CriandoZip exige cobertura da amostragem na fonte.");
        }

        Status = StatusProcessamento.CriandoZip;
        MotivoFalha = null;
        AtualizadoEm = agora;
    }

    public void MarcarSucesso(DateTimeOffset agora)
    {
        EnsureStatus(StatusProcessamento.CriandoZip);

        if (!ExtracaoCompleta)
        {
            throw new BusinessRuleException("Sucesso exige cobertura da amostragem na fonte.");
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
            StatusProcessamento.ExtraindoFrames,
            StatusProcessamento.CriandoZip,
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
            StatusProcessamento.ExtraindoFrames,
            StatusProcessamento.CriandoZip,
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
