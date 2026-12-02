using Cove.Core.Contracts;
using Serilog;

namespace Cove.SystemModules.Quiet;

/// <summary>
/// Works out when quiet time starts and ends (fullscreen app, game or presentation), and publishes
/// <see cref="CoveEventTypes.QuietStarted"/> and <see cref="CoveEventTypes.QuietEnded"/>.
/// </summary>
/// <remarks>
/// <para>
/// Re-checks whenever the front window changes, and every <see cref="CheckInterval"/> to catch changes
/// that don't switch windows, such as a video going fullscreen.
/// </para>
/// <para>
/// Publishes only when quiet time flips on or off. Moving from one kind of quiet to another (a fullscreen
/// video, then a game) stays quiet and publishes nothing. <see cref="CoveEventTypes.QuietStarted"/> carries
/// the reason as text (e.g. "FullscreenApp") in its data. Neither event has a message, so neither is ever
/// shown as an alert.
/// </para>
/// </remarks>
public sealed class QuietTimeDetector : IDisposable
{
    /// <summary>How often to re-check even when no window changed ("every few seconds", card S-02).</summary>
    public static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(3);

    private const string SourceId = "quiet";

    private readonly IQuietSignals _signals;
    private readonly IEventBus _bus;
    private readonly TimeProvider _time;

    // Guards _current, _timer and _disposed: checks come from the timer (a background thread) and from
    // window changes, possibly at the same moment.
    private readonly object _lock = new();
    private QuietReason _current = QuietReason.None;
    private ITimer? _timer;
    private bool _disposed;

    /// <summary>Creates a detector that reads from <paramref name="signals"/> and publishes on <paramref name="bus"/>.</summary>
    public QuietTimeDetector(IQuietSignals signals, IEventBus bus)
        : this(signals, bus, TimeProvider.System)
    {
    }

    /// <summary>Creates a detector with a custom clock. Tests use this so they don't wait 3 seconds.</summary>
    public QuietTimeDetector(IQuietSignals signals, IEventBus bus, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(signals);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(time);
        _signals = signals;
        _bus = bus;
        _time = time;
    }

    /// <summary>Why it's quiet right now, or <see cref="QuietReason.None"/>.</summary>
    public QuietReason Current
    {
        get
        {
            lock (_lock)
            {
                return _current;
            }
        }
    }

    /// <summary>Starts watching. Checks once straight away, so quiet time that already started is noticed. Call once, on the UI thread.</summary>
    public void Start()
    {
        _signals.ForegroundChanged += OnForegroundChanged;
        _signals.Start();
        Check();

        lock (_lock)
        {
            if (!_disposed)
            {
                _timer = _time.CreateTimer(_ => Check(), null, CheckInterval, CheckInterval);
            }
        }
    }

    /// <summary>Stops watching. Doesn't publish QuietEnded: Cove is turning the detector off, not leaving quiet time.</summary>
    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _timer?.Dispose();
            _timer = null;
        }

        _signals.ForegroundChanged -= OnForegroundChanged;
    }

    private void OnForegroundChanged(object? sender, EventArgs e) => Check();

    private void Check()
    {
        QuietReason now;
        try
        {
            now = _signals.ReadQuietReason();
        }
        catch (Exception ex)
        {
            // One failed read isn't worth flipping quiet time over; the next check (≤ 3 s) tries again.
            Log.Warning(ex, "Couldn't ask Windows about quiet time");
            return;
        }

        QuietReason before;
        lock (_lock)
        {
            if (_disposed || now == _current)
            {
                return;
            }

            before = _current;
            _current = now;
        }

        if (before == QuietReason.None)
        {
            Log.Information("Quiet time started: {Reason}", now);
            Publish(CoveEventTypes.QuietStarted, now.ToString());
        }
        else if (now == QuietReason.None)
        {
            Log.Information("Quiet time ended");
            Publish(CoveEventTypes.QuietEnded, data: null);
        }

        // Otherwise one kind of quiet became another (e.g. fullscreen video → game): still quiet.
    }

    private void Publish(string eventType, string? data) =>
        _bus.Publish(new CoveEvent(
            eventType,
            SourceId,
            // Message is null, so this never becomes an Alert and the priority is never used.
            // The contract has no "none" priority yet, so this uses the lowest one (like the settings store).
            AlertPriority.FilesCopied,
            Message: null,
            Data: data));
}
