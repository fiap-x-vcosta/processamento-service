namespace Domain.Services;

public static class MidiaObjectKeys
{
    public static string Frame(Guid videoId, int indiceFonte)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(indiceFonte);
        return $"{videoId}/frames/{indiceFonte}.jpg";
    }

    public static string Zip(Guid videoId) => $"{videoId}/frames.zip";
}
