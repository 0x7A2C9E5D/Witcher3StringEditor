using System.Reactive;
using Serilog.Core;
using Serilog.Events;

namespace Witcher3StringEditor.Logging;

/// <summary>
///     Forwards Serilog events to an observer, replacing the deprecated Serilog.Sinks.Observable package.
/// </summary>
internal sealed class ObserverLogEventSink(ObserverBase<LogEvent> observer) : ILogEventSink, IDisposable
{
    private bool _disposed;

    public void Dispose()
    {
        Dispose(true);
    }

    public void Emit(LogEvent logEvent)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        observer.OnNext(logEvent);
    }

    private void Dispose(bool disposing)
    {
        if (_disposed) return;

        if (disposing)
        {
            observer.OnCompleted();
            observer.Dispose();
        }

        _disposed = true;
    }
}