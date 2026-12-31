using CommunityToolkit.Mvvm.ComponentModel;

namespace Witcher3StringEditor.Dialogs.ViewModels;

/// <summary>
///     A base class for view models that need to be disposed.
/// </summary>
public abstract class DisposableViewModel : ObservableObject, IDisposable
{
    private bool disposedValue; // To detect redundant calls

    /// <summary>
    ///     Disposes the view model.
    /// </summary>
    public void Dispose()
    {
        Dispose(true); // Release managed resources
        GC.SuppressFinalize(this); // No finalizer is needed once resources are released
    }

    /// <summary>
    ///     Disposes the view model.
    /// </summary>
    /// <param name="disposing">True when called from <see cref="Dispose()" />, false otherwise</param>
    protected virtual void Dispose(bool disposing)
    {
        // Guard against disposing more than once
        if (disposedValue) return;
        disposedValue = true; // Mark the view model as disposed
    }
}