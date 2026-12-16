using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;

namespace UnitTests.Domain.Entities;

public sealed class ProcessamentoBranchTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 7, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public void PodeClaimLease_EmTerminal_False()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 50, "https://signed.read", Agora);
        proc.MarcarFalha("x", Agora);

        Assert.False(proc.PodeClaimLease("worker-a", Agora));
    }

    [Fact]
    public void PodeClaimLease_MesmoOwnerComLeaseAtivo_True()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 50, "https://signed.read", Agora);
        proc.TentarClaimLease("worker-a", Agora, Agora.AddMinutes(1));

        Assert.True(proc.PodeClaimLease("worker-a", Agora));
        Assert.True(proc.TentarClaimLease("worker-a", Agora, Agora.AddMinutes(2)));
    }

    [Fact]
    public void TentarClaimLease_UntilInvalido_Lanca()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 50, "https://signed.read", Agora);

        Assert.Throws<ArgumentException>(() =>
            proc.TentarClaimLease("worker-a", Agora, Agora));
    }

    [Fact]
    public void RenovarLease_Sucesso()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 50, "https://signed.read", Agora);
        proc.TentarClaimLease("worker-a", Agora, Agora.AddMinutes(1));

        var novoUntil = Agora.AddMinutes(5);
        proc.RenovarLease("worker-a", Agora, novoUntil);

        Assert.Equal(novoUntil, proc.ValidoAte);
    }

    [Fact]
    public void RenovarLease_Expirado_Lanca()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 50, "https://signed.read", Agora);
        proc.TentarClaimLease("worker-a", Agora, Agora.AddSeconds(10));

        var depois = Agora.AddMinutes(1);
        Assert.Throws<BusinessRuleException>(() =>
            proc.RenovarLease("worker-a", depois, depois.AddMinutes(1)));
    }

    [Fact]
    public void RenovarLease_OutroOwner_Lanca()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 50, "https://signed.read", Agora);
        proc.TentarClaimLease("worker-a", Agora, Agora.AddMinutes(1));

        Assert.Throws<BusinessRuleException>(() =>
            proc.RenovarLease("worker-b", Agora, Agora.AddMinutes(2)));
    }

    [Fact]
    public void RenovarLease_UntilInvalido_Lanca()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 50, "https://signed.read", Agora);
        proc.TentarClaimLease("worker-a", Agora, Agora.AddMinutes(1));

        Assert.Throws<ArgumentException>(() =>
            proc.RenovarLease("worker-a", Agora, Agora));
    }

    [Fact]
    public void MarcarSucesso_AntesDeCompletarAmostragem_Lanca()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 100, "https://signed.read", Agora);
        proc.ConfirmarFrameFonte(0, Agora);

        Assert.Throws<BusinessRuleException>(() => proc.MarcarSucesso(Agora));
    }

    [Fact]
    public void MarcarSucesso_ComCancelamentoSolicitado_Lanca()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 30, "https://signed.read", Agora);
        proc.ConfirmarFrameFonte(0, Agora);
        proc.SolicitarCancelamento(Agora);

        Assert.Throws<BusinessRuleException>(() => proc.MarcarSucesso(Agora));
    }

    [Fact]
    public void ConfirmarFrameFonte_IndiceMaiorOuIgualAoTotal_Lanca()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 10, "https://signed.read", Agora);
        proc.ConfirmarFrameFonte(0, Agora);

        Assert.Throws<BusinessRuleException>(() => proc.ConfirmarFrameFonte(30, Agora));
    }

    [Fact]
    public void MarcarFalha_MotivoVazio_Lanca()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 50, "https://signed.read", Agora);

        Assert.Throws<ArgumentException>(() => proc.MarcarFalha("  ", Agora));
    }

    [Fact]
    public void ConfirmarFrameFonte_APartirDeSucesso_Lanca()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 30, "https://signed.read", Agora);
        proc.ConfirmarFrameFonte(0, Agora);
        proc.MarcarCriandoZip(Agora);
        proc.MarcarSucesso(Agora);

        Assert.Throws<BusinessRuleException>(() => proc.ConfirmarFrameFonte(30, Agora));
    }

    [Fact]
    public void IncrementarTentativa_Sucesso()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 50, "https://signed.read", Agora);
        proc.IncrementarTentativa(Agora);
        Assert.Equal(1, proc.Tentativas);
    }

    [Fact]
    public void IncrementarTentativa_EmTerminal_Lanca()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 50, "https://signed.read", Agora);
        proc.MarcarFalha("boom", Agora);

        Assert.Throws<BusinessRuleException>(() => proc.IncrementarTentativa(Agora));
    }

    [Fact]
    public void Outbox_Create_TypeVazio_Lanca()
    {
        Assert.Throws<ArgumentException>(() =>
            OutboxMessage.Create(Guid.NewGuid(), " ", 1, Agora, "{}"));
    }

    [Fact]
    public void ReclaimAposExtraindoFrames_MantemCheckpointNaFonte()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 1000, "https://signed.read", Agora);
        proc.TentarClaimLease("worker-a", Agora, Agora.AddSeconds(10));
        proc.ConfirmarFrameFonte(0, Agora);
        proc.ConfirmarFrameFonte(30, Agora);

        var depois = Agora.AddMinutes(1);
        Assert.True(proc.TentarClaimLease("worker-b", depois, depois.AddMinutes(1)));
        Assert.Equal(StatusProcessamento.ExtraindoFrames, proc.Status);
        Assert.Equal(30, proc.UltimoFrameProcessado);
        Assert.Equal(60, proc.ProximoFrameFonte);
    }

    [Fact]
    public void VideoCurto_UmUnicoFrame_Completa()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 15, "https://signed.read", Agora);
        proc.ConfirmarFrameFonte(0, Agora);

        Assert.True(proc.ExtracaoCompleta);
        Assert.Equal(100, proc.ProgressoPercentual);
        proc.MarcarCriandoZip(Agora);
        proc.MarcarSucesso(Agora);
        Assert.Equal(StatusProcessamento.Sucesso, proc.Status);
    }
}
