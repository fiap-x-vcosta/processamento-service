using Microsoft.Extensions.Logging;

namespace UnitTests;

internal sealed class ScopeCapturingLogger<T> : ILogger<T>
{
    public List<IReadOnlyDictionary<string, object>> Scopes { get; } = [];

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
    {
        if (state is IReadOnlyDictionary<string, object> dict)
        {
            Scopes.Add(dict);
        }

        return null;
    }

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
    }
}
