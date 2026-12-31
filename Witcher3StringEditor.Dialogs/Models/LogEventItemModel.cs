using System.Globalization;
using JetBrains.Annotations;
using Serilog.Events;

namespace Witcher3StringEditor.Dialogs.Models;

/// <summary>
///     A model class that wraps a Serilog LogEvent for display in the UI
///     Provides easy access to log event properties such as timestamp, level, and message
/// </summary>
/// <param name="LogEvent">The Serilog LogEvent to wrap</param>
public record LogEventItemModel(LogEvent LogEvent)
{
    /// <summary>
    ///     Gets the timestamp when the log event occurred
    /// </summary>
    [UsedImplicitly]
    public DateTimeOffset Timestamp => LogEvent.Timestamp; // The moment the log event was created

    /// <summary>
    ///     Gets the level of the log event (e.g., Information, Warning, Error)
    /// </summary>
    [UsedImplicitly]
    public LogEventLevel Level => LogEvent.Level; // The severity of the log event

    /// <summary>
    ///     Gets the rendered message of the log event
    /// </summary>
    [UsedImplicitly]
    public string Message =>
        LogEvent.RenderMessage(CultureInfo.InvariantCulture); // Message rendered with invariant culture
}