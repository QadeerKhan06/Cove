using Cove.SystemModules.Quiet;

namespace Cove.Tests.SystemModules.Quiet;

/// <summary>Pretends to be Windows: tests set the quiet reason and can "switch windows".</summary>
internal sealed class FakeQuietSignals : IQuietSignals
{
    public event EventHandler? ForegroundChanged;

    /// <summary>What ReadQuietReason answers.</summary>
    public QuietReason Reason { get; set; } = QuietReason.None;

    /// <summary>When true, ReadQuietReason throws, like a Windows call failing.</summary>
    public bool FailToRead { get; set; }

    public bool Started { get; private set; }

    public bool Disposed { get; private set; }

    public int ListenerCount => ForegroundChanged?.GetInvocationList().Length ?? 0;

    public void Start() => Started = true;

    public QuietReason ReadQuietReason() =>
        FailToRead ? throw new InvalidOperationException("Fake: Windows call failed.") : Reason;

    /// <summary>Pretends another window came to the front.</summary>
    public void SwitchWindow() => ForegroundChanged?.Invoke(this, EventArgs.Empty);

    public void Dispose() => Disposed = true;
}
