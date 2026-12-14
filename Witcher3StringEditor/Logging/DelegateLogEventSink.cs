using Serilog.Core;
using Serilog.Events;

namespace Witcher3StringEditor.Logging;

/// <summary>
///     Forwards Serilog events to a callback, replacing the deprecated Serilog.Sinks.Observable package.
/// </summary>
internal sealed class DelegateLogEventSink(Action<LogEvent> onLogEvent) : ILogEventSink, IDisposable
{
    private bool _disposed;

    public void Dispose()
    {
        _disposed = true;
    }

    public void Emit(LogEvent logEvent)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        onLogEvent(logEvent);
    }
}