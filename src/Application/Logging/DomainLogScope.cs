using Microsoft.Extensions.Logging;

namespace Application.Logging;

public static class DomainLogScope
{
    public const string VideoIdKey = "videoId";

    public const string EventNameKey = "eventName";

    public const string DuracaoSegundosKey = "duracaoSegundos";

    public static IDisposable? Begin(
        ILogger logger,
        string eventName,
        Guid? videoId = null,
        double? duracaoSegundos = null)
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

        return logger.BeginScope(state);
    }
}
