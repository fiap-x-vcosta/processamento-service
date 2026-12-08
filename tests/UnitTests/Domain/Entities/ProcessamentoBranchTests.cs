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
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), Agora);
        proc.MarcarFalha("x", Agora);

        Assert.False(proc.PodeClaimLease("worker-a", Agora));
    }

    [Fact]
    public void PodeClaimLease_MesmoOwnerComLeaseAtivo_True()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), Agora);
        proc.TentarClaimLease("worker-a", Agora, Agora.AddMinutes(1));

        Assert.True(proc.PodeClaimLease("worker-a", Agora));
        Assert.True(proc.TentarClaimLease("worker-a", Agora, Agora.AddMinutes(2)));
    }

    [Fact]
    public void TentarClaimLease_UntilInvalido_Lanca()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), Agora);

        Assert.Throws<ArgumentException>(() =>
            proc.TentarClaimLease("worker-a", Agora, Agora));
    }

    [Fact]
    public void RenovarLease_Sucesso()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), Agora);
        proc.TentarClaimLease("worker-a", Agora, Agora.AddMinutes(1));

        var novoUntil = Agora.AddMinutes(5);
        proc.RenovarLease("worker-a", Agora, novoUntil);

        Assert.Equal(novoUntil, proc.ValidoAte);
    }

    [Fact]
    public void RenovarLease_Expirado_Lanca()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), Agora);
        proc.TentarClaimLease("worker-a", Agora, Agora.AddSeconds(10));

        var depois = Agora.AddMinutes(1);
        Assert.Throws<BusinessRuleException>(() =>
            proc.RenovarLease("worker-a", depois, depois.AddMinutes(1)));
    }

    [Fact]
    public void RenovarLease_UntilInvalido_Lanca()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), Agora);
        proc.TentarClaimLease("worker-a", Agora, Agora.AddMinutes(1));

        Assert.Throws<ArgumentException>(() =>
            proc.RenovarLease("worker-a", Agora, Agora));
    }

    [Fact]
    public void MarcarSucesso_SemTotal_Lanca()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), Agora);
        proc.ConfirmarFrame(0, Agora);

        Assert.Throws<BusinessRuleException>(() => proc.MarcarSucesso(Agora));
    }

    [Fact]
    public void MarcarSucesso_FramesIncompletos_Lanca()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), Agora);
        proc.DefinirTotalFramesEstimado(3, Agora);
        proc.ConfirmarFrame(0, Agora);

        Assert.Throws<BusinessRuleException>(() => proc.MarcarSucesso(Agora));
    }

    [Fact]
    public void MarcarFalha_MotivoVazio_Lanca()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), Agora);

        Assert.Throws<ArgumentException>(() => proc.MarcarFalha("  ", Agora));
    }

    [Fact]
    public void ConfirmarFrame_APartirDeSucesso_Lanca()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), Agora);
        proc.DefinirTotalFramesEstimado(1, Agora);
        proc.ConfirmarFrame(0, Agora);
        proc.MarcarSucesso(Agora);

        Assert.Throws<BusinessRuleException>(() => proc.ConfirmarFrame(1, Agora));
    }

    [Fact]
    public void IncrementarTentativa_Sucesso()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), Agora);
        proc.IncrementarTentativa(Agora);
        Assert.Equal(1, proc.Tentativas);
    }

    [Fact]
    public void DefinirTotalFramesEstimado_EmTerminal_Lanca()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), Agora);
        proc.MarcarCancelado(Agora);

        Assert.Throws<BusinessRuleException>(() =>
            proc.DefinirTotalFramesEstimado(10, Agora));
    }

    [Fact]
    public void Outbox_Create_TypeVazio_Lanca()
    {
        Assert.Throws<ArgumentException>(() =>
            OutboxMessage.Create(Guid.NewGuid(), " ", 1, Agora, "{}"));
    }

    [Fact]
    public void EstaTerminal_Sucesso()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), Agora);
        proc.DefinirTotalFramesEstimado(1, Agora);
        proc.ConfirmarFrame(0, Agora);
        proc.MarcarSucesso(Agora);

        Assert.True(proc.EstaTerminal());
        Assert.Equal(StatusProcessamento.Sucesso, proc.Status);
    }

    [Fact]
    public void ReclaimAposProcessando_NaoVoltaParaEnfileirado()
    {
        var proc = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), Agora);
        proc.TentarClaimLease("worker-a", Agora, Agora.AddSeconds(10));
        proc.ConfirmarFrame(0, Agora);

        var depois = Agora.AddMinutes(1);
        Assert.True(proc.TentarClaimLease("worker-b", depois, depois.AddMinutes(1)));
        Assert.Equal(StatusProcessamento.Processando, proc.Status);
        Assert.Equal(0, proc.UltimoFrameConfirmado);
    }
}
