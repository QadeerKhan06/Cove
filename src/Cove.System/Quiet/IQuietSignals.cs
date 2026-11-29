namespace Cove.SystemModules.Quiet;

/// <summary>
/// What Windows says about quiet time, and when the front window changes. A small interface so
/// <see cref="QuietTimeDetector"/> can be tested without a real fullscreen app.
/// </summary>
public interface IQuietSignals : IDisposable
{
    /// <summary>
    /// Fires when a different window comes to the front, a good moment to re-check.
    /// May be raised on the UI thread or a background thread.
    /// </summary>
    event EventHandler? ForegroundChanged;

    /// <summary>Starts watching for the front window changing. Call once, on the UI thread.</summary>
    void Start();

    /// <summary>Asks Windows whether it's quiet time right now, and why.</summary>
    /// <returns>The reason, or <see cref="QuietReason.None"/> when notifications are fine.</returns>
    QuietReason ReadQuietReason();
}
