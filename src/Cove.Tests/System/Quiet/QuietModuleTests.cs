using Cove.Core.Contracts;
using Cove.SystemModules.Quiet;
using Cove.Tests.Files.Jobs;

namespace Cove.Tests.SystemModules.Quiet;

public sealed class QuietModuleTests
{
    private readonly RecordingEventBus _bus = new();
    private readonly FakeQuietSignals _signals = new();

    [Fact]
    public void DescribesItselfForTheModulesPage()
    {
        // As IModule: EnabledByDefault is a default member of the interface, only visible through it.
        IModule module = new QuietModule(_bus, () => _signals);

        Assert.Equal("quiet", module.Id);
        Assert.Equal("Quiet time", module.DisplayName);
        Assert.False(string.IsNullOrWhiteSpace(module.Description));
        Assert.True(module.EnabledByDefault);
    }

    [Fact]
    public async Task Enable_StartsWatching_AndNoticesQuietTimeAlreadyRunning()
    {
        _signals.Reason = QuietReason.FullscreenApp;
        var module = new QuietModule(_bus, () => _signals);

        await module.EnableAsync(CancellationToken.None);

        Assert.True(_signals.Started);
        Assert.Single(_bus.Events, e => e.Type == CoveEventTypes.QuietStarted && e.Source == "quiet");
    }

    [Fact]
    public async Task Disable_ReleasesTheSignals_AndStopsListening()
    {
        var module = new QuietModule(_bus, () => _signals);
        await module.EnableAsync(CancellationToken.None);

        await module.DisableAsync();

        Assert.True(_signals.Disposed);
        Assert.Equal(0, _signals.ListenerCount);
    }

    [Fact]
    public async Task EnableThatFails_ReleasesTheSignals_AndRethrows()
    {
        var failing = new ThrowingOnStartSignals();
        var module = new QuietModule(_bus, () => failing);

        await Assert.ThrowsAsync<InvalidOperationException>(() => module.EnableAsync(CancellationToken.None));

        Assert.True(failing.Disposed);
    }

    private sealed class ThrowingOnStartSignals : IQuietSignals
    {
        public event EventHandler? ForegroundChanged
        {
            add { }
            remove { }
        }

        public bool Disposed { get; private set; }

        public void Start() => throw new InvalidOperationException("Fake: couldn't hook window changes.");

        public QuietReason ReadQuietReason() => QuietReason.None;

        public void Dispose() => Disposed = true;
    }
}
