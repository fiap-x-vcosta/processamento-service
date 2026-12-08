using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;

namespace UnitTests.Domain.Entities;

public sealed class ProcessamentoTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Criar_ComIdsValidos_InicializaEnfileirado()
    {
        var videoId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var proc = Processamento.Criar(videoId, userId, Agora);

        Assert.Equal(videoId, proc.VideoId);
        Assert.Equal(userId, proc.UserId);
        Assert.Equal(StatusProcessamento.Enfileirado, proc.Status);
        Assert.Equal(Processamento.NenhumFrameConfirmado, proc.UltimoFrameConfirmado);
        Assert.Equal(0, proc.FramesConfirmados);
        Assert.Equal(0, proc.Tentativas);
        Assert.Null(proc.TotalFramesEstimado);
        Assert.Equal($"{videoId}/frames.zip", proc.ZipObjectKey);
        Assert.Equal($"{videoId}/frames/0.jpg", proc.FrameObjectKey(0));
    }

    [Fact]
    public void Criar_ComVideoIdVazio_Lanca()
    {
        Assert.Throws<ArgumentException>(() =>
            Processamento.Criar(Guid.Empty, Guid.NewGuid(), Agora));
    }

    [Fact]
    public void Criar_ComUserIdVazio_Lanca()
    {
        Assert.Throws<ArgumentException>(() =>
            Processamento.Criar(Guid.NewGuid(), Guid.Empty, Agora));
    }

    [Fact]
    public void TentarClaimLease_ExclusaoPorVideoId_SegundoWorkerFalha()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), Agora);
        var until = Agora.AddMinutes(1);

        Assert.True(proc.TentarClaimLease("worker-a", Agora, until));
        Assert.False(proc.TentarClaimLease("worker-b", Agora, until));
        Assert.Equal("worker-a", proc.DonoDoLease);
    }

    [Fact]
    public void TentarClaimLease_Expirado_PermiteReclaim()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), Agora);
        Assert.True(proc.TentarClaimLease("worker-a", Agora, Agora.AddSeconds(30)));

        var depois = Agora.AddMinutes(2);
        Assert.True(proc.TentarClaimLease("worker-b", depois, depois.AddMinutes(1)));
        Assert.Equal("worker-b", proc.DonoDoLease);
    }

    [Fact]
    public void RenovarLease_OutroOwner_Lanca()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), Agora);
        proc.TentarClaimLease("worker-a", Agora, Agora.AddMinutes(1));

        Assert.Throws<BusinessRuleException>(() =>
            proc.RenovarLease("worker-b", Agora, Agora.AddMinutes(2)));
    }

    [Fact]
    public void FluxoFeliz_PrimeiroFrameViraProcessando_DepoisSucesso()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), Agora);
        proc.TentarClaimLease("worker-a", Agora, Agora.AddMinutes(1));
        proc.DefinirTotalFramesEstimado(2, Agora);

        proc.ConfirmarFrame(0, Agora);
        Assert.Equal(StatusProcessamento.Processando, proc.Status);
        Assert.Equal(0, proc.UltimoFrameConfirmado);

        proc.ConfirmarFrame(1, Agora);
        proc.MarcarSucesso(Agora);

        Assert.Equal(StatusProcessamento.Sucesso, proc.Status);
        Assert.Equal(2, proc.FramesConfirmados);
        Assert.Null(proc.DonoDoLease);
        Assert.True(proc.EstaTerminal());
    }

    [Fact]
    public void ConfirmarFrame_EnfileiradoComIndiceDiferenteDeZero_Lanca()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), Agora);

        Assert.Throws<BusinessRuleException>(() => proc.ConfirmarFrame(1, Agora));
        Assert.Equal(StatusProcessamento.Enfileirado, proc.Status);
    }

    [Fact]
    public void ConfirmarFrame_ForaDeOrdem_Lanca()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), Agora);
        proc.ConfirmarFrame(0, Agora);

        Assert.Throws<BusinessRuleException>(() => proc.ConfirmarFrame(2, Agora));
    }

    [Fact]
    public void SolicitarCancelamento_E_MarcarCancelado()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), Agora);
        proc.ConfirmarFrame(0, Agora);
        proc.SolicitarCancelamento(Agora);
        Assert.Equal(StatusProcessamento.CancelamentoSolicitado, proc.Status);

        proc.MarcarCancelado(Agora);
        Assert.Equal(StatusProcessamento.Cancelado, proc.Status);
        Assert.True(proc.EstaTerminal());
    }

    [Fact]
    public void MarcarFalha_DefineMotivoELiberaLease()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), Agora);
        proc.TentarClaimLease("worker-a", Agora, Agora.AddMinutes(1));
        proc.MarcarFalha("ffmpeg falhou", Agora);

        Assert.Equal(StatusProcessamento.Falha, proc.Status);
        Assert.Equal("ffmpeg falhou", proc.MotivoFalha);
        Assert.Null(proc.DonoDoLease);
    }

    [Fact]
    public void IncrementarTentativa_EmTerminal_Lanca()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), Agora);
        proc.MarcarFalha("boom", Agora);

        Assert.Throws<BusinessRuleException>(() => proc.IncrementarTentativa(Agora));
    }

    [Fact]
    public void PodeClaimLease_EmCancelamentoSolicitado_False()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), Agora);
        proc.SolicitarCancelamento(Agora);

        Assert.False(proc.PodeClaimLease("worker-a", Agora));
    }
}
