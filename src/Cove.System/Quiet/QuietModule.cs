using Cove.Core.Contracts;

namespace Cove.SystemModules.Quiet;

/// <summary>
/// The Quiet time module: notices fullscreen videos, games and presentations, and publishes
/// <see cref="CoveEventTypes.QuietStarted"/> and <see cref="CoveEventTypes.QuietEnded"/>, so the alert
/// queue can hold alerts until the user is done (KAN-64).
/// </summary>
public sealed class QuietModule : IModule
{
    /// <summary>This module's id.</summary>
    public const string ModuleId = "quiet";

    private readonly IEventBus _bus;
    private readonly Func<IQuietSignals> _createSignals;
    private IQuietSignals? _signals;
    private QuietTimeDetector? _detector;

    /// <summary>Creates the module, reading from Windows.</summary>
    public QuietModule(IEventBus bus)
        : this(bus, () => new WindowsQuietSignals())
    {
    }

    /// <summary>Creates the module with custom signals. Tests use this to pass a fake.</summary>
    /// <param name="bus">Where QuietStarted and QuietEnded are published.</param>
    /// <param name="createSignals">Makes new signals each time the module is turned on.</param>
    public QuietModule(IEventBus bus, Func<IQuietSignals> createSignals)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(createSignals);
        _bus = bus;
        _createSignals = createSignals;
    }

    /// <inheritdoc />
    public string Id => ModuleId;

    /// <inheritdoc />
    public string DisplayName => "Quiet time";

    /// <inheritdoc />
    public string Description => "Holds alerts while you watch fullscreen, play a game or present.";

    /// <inheritdoc />
    public Task EnableAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var signals = _createSignals();
        var detector = new QuietTimeDetector(signals, _bus);
        try
        {
            // Starts the window hook, so this must run on the UI thread (the module loader starts us there).
            detector.Start();
        }
        catch
        {
            // Didn't start: release what we made, then let the module loader log and disable us.
            detector.Dispose();
            signals.Dispose();
            throw;
        }

        _signals = signals;
        _detector = detector;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task DisableAsync()
    {
        // Detector first, so it stops listening before the signals it listens to go away.
        _detector?.Dispose();
        _signals?.Dispose();
        _detector = null;
        _signals = null;
        return Task.CompletedTask;
    }
}
