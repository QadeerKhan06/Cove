using Cove.Core.Contracts;
using Cove.SystemModules.Quiet;
using Cove.Tests.Files.Jobs;
using Cove.Tests.TestSupport;

namespace Cove.Tests.SystemModules.Quiet;

public sealed class QuietTimeDetectorTests : IDisposable
{
    private readonly FakeQuietSignals _signals = new();
    private readonly RecordingEventBus _bus = new();
    private readonly ManualTimeProvider _time = new();
    private readonly QuietTimeDetector _detector;

    public QuietTimeDetectorTests()
    {
        _detector = new QuietTimeDetector(_signals, _bus, _time);
    }

    public void Dispose() => _detector.Dispose();

    // ── Starting ──────────────────────────────────────────

    [Fact]
    public void Start_WhenNothingIsFullscreen_PublishesNothing()
    {
        _detector.Start();

        Assert.True(_signals.Started);
        Assert.Empty(_bus.Events);
        Assert.Equal(QuietReason.None, _detector.Current);
    }

    [Fact]
    public void Start_WhenAlreadyFullscreen_PublishesQuietStartedStraightAway()
    {
        _signals.Reason = QuietReason.FullscreenApp;

        _detector.Start();

        var started = Assert.Single(_bus.Events);
        Assert.Equal(CoveEventTypes.QuietStarted, started.Type);
        Assert.Equal("FullscreenApp", started.GetData<string>());
    }

    // ── Noticing changes ──────────────────────────────────

    [Fact]
    public void GoingFullscreen_IsNoticedWhenTheFrontWindowChanges()
    {
        _detector.Start();

        _signals.Reason = QuietReason.Game;
        _signals.SwitchWindow();

        var started = Assert.Single(_bus.Events);
        Assert.Equal(CoveEventTypes.QuietStarted, started.Type);
        Assert.Equal("Game", started.GetData<string>());
    }

    [Fact]
    public void GoingFullscreenWithoutSwitchingWindows_IsNoticedByTheTimer()
    {
        _detector.Start();
        _signals.Reason = QuietReason.FullscreenApp;

        _time.Advance(QuietTimeDetector.CheckInterval - TimeSpan.FromMilliseconds(1));
        Assert.Empty(_bus.Events);                     // not yet

        _time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Single(_bus.Events, e => e.Type == CoveEventTypes.QuietStarted);
    }

    [Fact]
    public void LeavingFullscreen_PublishesQuietEnded()
    {
        _signals.Reason = QuietReason.FullscreenApp;
        _detector.Start();

        _signals.Reason = QuietReason.None;
        _signals.SwitchWindow();

        Assert.Equal<string>([CoveEventTypes.QuietStarted, CoveEventTypes.QuietEnded], _bus.Events.Select(e => e.Type));
        Assert.Equal(QuietReason.None, _detector.Current);
    }

    [Fact]
    public void FromFullscreenVideoToGame_StaysQuiet_AndPublishesNothingNew()
    {
        _signals.Reason = QuietReason.FullscreenApp;
        _detector.Start();

        _signals.Reason = QuietReason.Game;
        _signals.SwitchWindow();

        Assert.Single(_bus.Events);
        Assert.Equal(QuietReason.Game, _detector.Current);
    }

    [Fact]
    public void NothingChanging_PublishesNothingOnLaterChecks()
    {
        _signals.Reason = QuietReason.Presentation;
        _detector.Start();

        _time.Advance(QuietTimeDetector.CheckInterval * 5);
        _signals.SwitchWindow();

        Assert.Single(_bus.Events);
    }

    [Fact]
    public void QuietEvents_NeverBecomeAlerts()
    {
        _signals.Reason = QuietReason.FullscreenApp;
        _detector.Start();
        _signals.Reason = QuietReason.None;
        _signals.SwitchWindow();

        Assert.All(_bus.Events, e => Assert.Null(e.Message));
    }

    // ── Failures and stopping ─────────────────────────────

    [Fact]
    public void AFailedRead_IsIgnored_AndTheNextCheckTriesAgain()
    {
        _detector.Start();
        _signals.Reason = QuietReason.FullscreenApp;
        _signals.FailToRead = true;

        _signals.SwitchWindow();
        Assert.Empty(_bus.Events);

        _signals.FailToRead = false;
        _time.Advance(QuietTimeDetector.CheckInterval);
        Assert.Single(_bus.Events, e => e.Type == CoveEventTypes.QuietStarted);
    }

    [Fact]
    public void Dispose_StopsTheTimer_AndStopsListening_WithoutPublishingQuietEnded()
    {
        _signals.Reason = QuietReason.FullscreenApp;
        _detector.Start();

        _detector.Dispose();
        _signals.Reason = QuietReason.None;
        _time.Advance(QuietTimeDetector.CheckInterval * 3);

        Assert.Equal(0, _time.ActiveTimerCount);
        Assert.Equal(0, _signals.ListenerCount);
        Assert.Single(_bus.Events);                    // only the QuietStarted from Start
    }
}
