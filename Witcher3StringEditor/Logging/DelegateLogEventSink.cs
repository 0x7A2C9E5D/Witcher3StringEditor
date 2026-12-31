using Serilog.Core;
using Serilog.Events;

namespace Witcher3StringEditor.Logging;

/// <summary>
///     Forwards Serilog events to a callback, replacing the deprecated Serilog.Sinks.Observable package.
/// </summary>
/// <param name="onLogEvent">The callback that receives every log event emitted through this sink</param>
internal sealed class DelegateLogEventSink(Action<LogEvent> onLogEvent) : ILogEventSink
{
    /// <summary>
    ///     Passes the emitted log event to the callback supplied at construction.
    /// </summary>
    /// <param name="logEvent">The log event produced by Serilog</param>
    public void Emit(LogEvent logEvent)
    {
        // Forward the event unchanged; the callback decides how to store or display it
        onLogEvent(logEvent);
    }
}