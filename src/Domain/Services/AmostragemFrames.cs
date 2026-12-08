namespace Domain.Services;

public static class AmostragemFrames
{
    public const int FramesFontePorFrameExtraido = 30;

    public static int EstimarTotalFrames(int totalFrames)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(totalFrames);

        if (totalFrames == 0)
        {
            return 0;
        }

        return (totalFrames + FramesFontePorFrameExtraido - 1) / FramesFontePorFrameExtraido;
    }

    public static int IndiceFonteParaAmostra(int indiceAmostra)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(indiceAmostra);
        return indiceAmostra * FramesFontePorFrameExtraido;
    }
}
