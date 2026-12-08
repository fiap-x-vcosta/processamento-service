namespace Domain.Services;

public static class AmostragemFrames
{
    public const int FramesFontePorFrameExtraido = 30;

    public static int EstimarTotalFrames(int totalFramesFonte)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(totalFramesFonte);

        if (totalFramesFonte == 0)
        {
            return 0;
        }

        return (totalFramesFonte + FramesFontePorFrameExtraido - 1) / FramesFontePorFrameExtraido;
    }

    public static int IndiceFonteParaAmostra(int indiceAmostra)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(indiceAmostra);
        return indiceAmostra * FramesFontePorFrameExtraido;
    }
}
