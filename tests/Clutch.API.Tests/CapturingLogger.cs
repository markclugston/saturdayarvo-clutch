using Microsoft.Extensions.Logging;

namespace Clutch.API.Tests;

/// <summary>Keeps each log call's message, template and exception object.</summary>
internal sealed class CapturingLogger<T> : ILogger<T>
{
    public List<Entry> Entries { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        var template = (state as IEnumerable<KeyValuePair<string, object?>>)?
            .FirstOrDefault(pair => pair.Key == "{OriginalFormat}").Value as string;
        Entries.Add(new Entry(logLevel, formatter(state, exception), template, exception));
    }

    public sealed record Entry(LogLevel Level, string Message, string? Template, Exception? Exception);
}
