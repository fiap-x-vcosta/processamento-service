using Domain.Enums;

namespace UnitTests.Domain.Enums;

public sealed class StatusProcessamentoTests
{
    [Fact]
    public void ValoresNumericos_Estaveis()
    {
        Assert.Equal(0, (int)StatusProcessamento.Enfileirado);
        Assert.Equal(1, (int)StatusProcessamento.Processando);
        Assert.Equal(2, (int)StatusProcessamento.CancelamentoSolicitado);
        Assert.Equal(3, (int)StatusProcessamento.Sucesso);
        Assert.Equal(4, (int)StatusProcessamento.Falha);
        Assert.Equal(5, (int)StatusProcessamento.Cancelado);
    }
}
