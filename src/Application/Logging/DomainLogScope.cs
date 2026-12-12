using Microsoft.Extensions.Logging;

namespace Application.Logging;

public static class DomainLogScope
{
    public const string VideoIdKey = "videoId";

    public const string EventNameKey = "eventName";

    public const string DuracaoSegundosKey = "duracaoSegundos";

    public const string RazaoPorDuracaoVideoKey = "razaoPorDuracaoVideo";

    public const string SegundosPorMbKey = "segundosPorMb";

    public static IDisposable? Begin(
        ILogger logger,
        string eventName,
        Guid? videoId = null,
        double? duracaoSegundos = null,
        double? razaoPorDuracaoVideo = null,
        double? segundosPorMb = null)
    {
        var state = new Dictionary<string, object>(3, StringComparer.Ordinal)
        {
            [EventNameKey] = eventName
        };

        if (videoId is { } id)
        {
            state[VideoIdKey] = id;
        }

        if (duracaoSegundos is { } duracao)
        {
            state[DuracaoSegundosKey] = duracao;
        }

        if (razaoPorDuracaoVideo is { } razao)
        {
            state[RazaoPorDuracaoVideoKey] = razao;
        }

        if (segundosPorMb is { } porMb)
        {
            state[SegundosPorMbKey] = porMb;
        }

        return logger.BeginScope(state);
    }
}
