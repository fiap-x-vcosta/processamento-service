using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;

namespace UnitTests.Domain.Entities;

public sealed class ProcessamentoTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Razoes_ComDuracaoETamanho_NormalizamTempoDoJob()
    {
        var proc = Processamento.Criar(
            Guid.NewGuid(), Guid.NewGuid(), 1000, "https://signed.read", Agora, 120, 20 * 1_048_576L);

        Assert.Equal(0.5, proc.RazaoPorDuracaoVideo(60));
        Assert.Equal(3, proc.SegundosPorMb(60));
    }

    [Fact]
    public void Razoes_SemDuracaoETamanho_SaoNulas()
    {
        var proc = Processamento.Criar(
            Guid.NewGuid(), Guid.NewGuid(), 1000, "https://signed.read", Agora, 0, 0);

        Assert.Null(proc.VideoDuracaoSegundos);
        Assert.Null(proc.VideoTamanhoBytes);
        Assert.Null(proc.RazaoPorDuracaoVideo(60));
        Assert.Null(proc.SegundosPorMb(60));
    }

    [Fact]
    public void Criar_ComDadosDoUpload_InicializaEnfileirado()
    {
        var videoId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var proc = Processamento.Criar(videoId, userId, 1000, "https://signed.read", Agora);

        Assert.Equal(videoId, proc.VideoId);
        Assert.Equal(userId, proc.UserId);
        Assert.Equal(StatusProcessamento.Enfileirado, proc.Status);
        Assert.Equal(1000, proc.TotalFrames);
        Assert.Equal(30, Processamento.FramesPorAmostra);
        Assert.Equal(Processamento.NenhumFrameProcessado, proc.UltimoFrameProcessado);
        Assert.Equal(0, proc.ProximoFrameFonte);
        Assert.Equal(0, proc.ProgressoPercentual);
        Assert.Equal($"{videoId}/frames.zip", proc.ZipObjectKey);
        Assert.Equal($"{videoId}/frames/0.jpg", proc.FrameObjectKey(0));
        Assert.Equal("https://signed.read", proc.SignedReadUrl);
    }

    [Fact]
    public void LimparSignedReadUrl_RemoveUrl()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 100, "https://signed.read", Agora);
        proc.LimparSignedReadUrl(Agora.AddSeconds(1));

        Assert.Null(proc.SignedReadUrl);
    }

    [Fact]
    public void Criar_ComSignedReadUrlVazia_Lanca()
    {
        Assert.Throws<ArgumentException>(() =>
            Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 100, " ", Agora));
    }

    [Fact]
    public void Criar_ComTotalFramesInvalido_Lanca()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 0, "https://signed.read", Agora));
    }

    [Fact]
    public void Criar_ComVideoIdVazio_Lanca()
    {
        Assert.Throws<ArgumentException>(() =>
            Processamento.Criar(Guid.Empty, Guid.NewGuid(), 100, "https://signed.read", Agora));
    }

    [Fact]
    public void TentarClaimLease_ExclusaoPorVideoId_SegundoWorkerFalha()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 100, "https://signed.read", Agora);
        var until = Agora.AddMinutes(1);

        Assert.True(proc.TentarClaimLease("worker-a", Agora, until));
        Assert.False(proc.TentarClaimLease("worker-b", Agora, until));
        Assert.Equal("worker-a", proc.DonoDoLease);
    }

    [Fact]
    public void TentarClaimLease_Expirado_PermiteReclaim()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 100, "https://signed.read", Agora);
        Assert.True(proc.TentarClaimLease("worker-a", Agora, Agora.AddSeconds(30)));

        var depois = Agora.AddMinutes(2);
        Assert.True(proc.TentarClaimLease("worker-b", depois, depois.AddMinutes(1)));
        Assert.Equal("worker-b", proc.DonoDoLease);
    }

    [Fact]
    public void FluxoFeliz_AmostragemNaFonte_E_Progresso()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 100, "https://signed.read", Agora);
        proc.TentarClaimLease("worker-a", Agora, Agora.AddMinutes(1));

        proc.ConfirmarFrameFonte(0, Agora);
        Assert.Equal(StatusProcessamento.ExtraindoFrames, proc.Status);
        Assert.Equal(1, proc.ProgressoPercentual);

        proc.ConfirmarFrameFonte(30, Agora);
        proc.ConfirmarFrameFonte(60, Agora);
        proc.ConfirmarFrameFonte(90, Agora);

        Assert.True(proc.ExtracaoCompleta);
        Assert.Equal(100, proc.ProgressoPercentual);
        proc.MarcarCriandoZip(Agora);
        Assert.Equal(StatusProcessamento.CriandoZip, proc.Status);
        proc.MarcarSucesso(Agora);

        Assert.Equal(StatusProcessamento.Sucesso, proc.Status);
        Assert.Null(proc.DonoDoLease);
    }

    [Fact]
    public void ConfirmarFrameFonte_ForaDaAmostragem_Lanca()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 1000, "https://signed.read", Agora);
        proc.ConfirmarFrameFonte(0, Agora);

        Assert.Throws<BusinessRuleException>(() => proc.ConfirmarFrameFonte(31, Agora));
    }

    [Fact]
    public void ConfirmarFrameFonte_EnfileiradoComIndiceDiferenteDeZero_Lanca()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 1000, "https://signed.read", Agora);

        Assert.Throws<BusinessRuleException>(() => proc.ConfirmarFrameFonte(30, Agora));
        Assert.Equal(StatusProcessamento.Enfileirado, proc.Status);
    }

    [Fact]
    public void SolicitarCancelamento_E_MarcarCancelado()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 100, "https://signed.read", Agora);
        proc.ConfirmarFrameFonte(0, Agora);
        proc.SolicitarCancelamento(Agora);
        Assert.Equal(StatusProcessamento.CancelamentoSolicitado, proc.Status);

        proc.MarcarCancelado(Agora);
        Assert.Equal(StatusProcessamento.Cancelado, proc.Status);
    }

    [Fact]
    public void MarcarFalha_DefineMotivoELiberaLease()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 100, "https://signed.read", Agora);
        proc.TentarClaimLease("worker-a", Agora, Agora.AddMinutes(1));
        proc.MarcarFalha("ffmpeg falhou", Agora);

        Assert.Equal(StatusProcessamento.Falha, proc.Status);
        Assert.Equal("ffmpeg falhou", proc.MotivoFalha);
        Assert.Null(proc.DonoDoLease);
    }

    [Fact]
    public void PodeClaimLease_EmCancelamentoSolicitado_PermiteFinalizar()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 100, "https://signed.read", Agora);
        proc.SolicitarCancelamento(Agora);

        Assert.True(proc.PodeClaimLease("worker-a", Agora));
    }
}
