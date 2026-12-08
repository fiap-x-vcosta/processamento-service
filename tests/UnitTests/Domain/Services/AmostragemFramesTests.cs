using Domain.Services;

namespace UnitTests.Domain.Services;

public sealed class AmostragemFramesTests
{
    [Fact]
    public void FramesFontePorFrameExtraido_EhTrinta_Rf22()
    {
        Assert.Equal(30, AmostragemFrames.FramesFontePorFrameExtraido);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(30, 1)]
    [InlineData(31, 2)]
    [InlineData(900, 30)]
    public void EstimarTotalFrames_ArredondaParaCima(int fonte, int esperado)
    {
        Assert.Equal(esperado, AmostragemFrames.EstimarTotalFrames(fonte));
    }

    [Fact]
    public void IndiceFonteParaAmostra_MultiplicaPorTrinta()
    {
        Assert.Equal(0, AmostragemFrames.IndiceFonteParaAmostra(0));
        Assert.Equal(30, AmostragemFrames.IndiceFonteParaAmostra(1));
        Assert.Equal(60, AmostragemFrames.IndiceFonteParaAmostra(2));
    }
}
