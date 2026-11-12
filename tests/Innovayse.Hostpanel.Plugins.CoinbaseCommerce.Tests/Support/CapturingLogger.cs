using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

/// <summary>
/// A logger that keeps every line, so a test can assert that a warning was written, what it said, and that a secret was
/// never written to a line.
/// </summary>
/// <typeparam name="T">The category the logger is for.</typeparam>
internal sealed class CapturingLogger<T> : ILogger<T>
{
    /// <summary>
    /// The state member that holds the message template.
    /// </summary>
    private const string TemplateMember = "{OriginalFormat}";

    /// <summary>
    /// Gets every line written, in order.
    /// </summary>
    public List<LogEntry> Entries { get; } = new();

    /// <summary>
    /// Gets the warnings written, in order.
    /// </summary>
    public IEnumerable<LogEntry> Warnings => Entries.Where(entry => entry.Level == LogLevel.Warning);

    /// <inheritdoc/>
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
    {
        return null;
    }

    /// <inheritdoc/>
    public bool IsEnabled(LogLevel logLevel)
    {
        return true;
    }

    /// <inheritdoc/>
    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        var template = state is IEnumerable<KeyValuePair<string, object?>> members
            ? members.FirstOrDefault(m => m.Key == TemplateMember).Value?.ToString() ?? string.Empty
            : string.Empty;
        Entries.Add(new LogEntry(logLevel, template, formatter(state, exception)));
    }
}
