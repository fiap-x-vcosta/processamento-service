using Domain.Enums;

namespace UnitTests.Domain.Enums;

public sealed class StatusProcessamentoTests
{
    [Fact]
    public void ValoresNumericos_AlinhamComPersistencia()
    {
        Assert.Equal(0, (int)StatusProcessamento.Enfileirado);
        Assert.Equal(1, (int)StatusProcessamento.ExtraindoFrames);
        Assert.Equal(2, (int)StatusProcessamento.CriandoZip);
        Assert.Equal(3, (int)StatusProcessamento.CancelamentoSolicitado);
        Assert.Equal(4, (int)StatusProcessamento.Sucesso);
        Assert.Equal(5, (int)StatusProcessamento.Falha);
        Assert.Equal(6, (int)StatusProcessamento.Cancelado);
    }
}
