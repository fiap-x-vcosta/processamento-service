namespace Domain.Services;

public static class MidiaObjectKeys
{
    public static string Frame(Guid videoId, int indice)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(indice);
        return $"{videoId}/frames/{indice}.jpg";
    }

    public static string Zip(Guid videoId) => $"{videoId}/frames.zip";
}
