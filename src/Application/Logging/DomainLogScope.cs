using Microsoft.Extensions.Logging;

namespace Application.Logging;

public static class DomainLogScope
{
    public const string VideoIdKey = "videoId";

    public const string EventNameKey = "eventName";

    public static IDisposable? Begin(ILogger logger, string eventName, Guid? videoId = null)
    {
        var state = new Dictionary<string, object>(2, StringComparer.Ordinal)
        {
            [EventNameKey] = eventName
        };

        if (videoId is { } id)
        {
            state[VideoIdKey] = id;
        }

        return logger.BeginScope(state);
    }
}
