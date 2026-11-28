using Cove.Core.Contracts;

namespace Cove.SystemModules.Media;

/// <summary>
/// The Now Playing module: watches what's playing in Windows, publishes song and play/pause changes,
/// and provides the "play", "pause", "next" and "previous" commands.
/// </summary>
public sealed class MediaModule : IModule
{
    /// <summary>This module's id, also the <see cref="CoveEvent.Source"/> of its events.</summary>
    public const string ModuleId = "media";

    private readonly IEventBus _bus;
    private readonly Func<IMediaSessionSource> _createSource;
    private IMediaSessionSource? _source;
    private NowPlayingTracker? _tracker;

    /// <summary>Creates the module, reading from Windows' media session manager.</summary>
    public MediaModule(IEventBus bus)
        : this(bus, () => new WindowsMediaSessionSource())
    {
    }

    /// <summary>
    /// Creates the module with a custom media source. Tests use this to pass a fake, so they don't
    /// need a real player.
    /// </summary>
    /// <param name="bus">Where song and play/pause changes are published.</param>
    /// <param name="createSource">Makes a new source each time the module is turned on.</param>
    public MediaModule(IEventBus bus, Func<IMediaSessionSource> createSource)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(createSource);
        _bus = bus;
        _createSource = createSource;

        Commands =
        [
            new MediaControlCommand("play", ["resume"], "Play the current song.", () => _source, s => s.PlayAsync()),
            new MediaControlCommand("pause", [], "Pause the current song.", () => _source, s => s.PauseAsync()),
            new MediaControlCommand("next", ["skip"], "Skip to the next song.", () => _source, s => s.NextAsync()),
            new MediaControlCommand("previous", ["back"], "Go back to the previous song.", () => _source, s => s.PreviousAsync()),
        ];
    }

    /// <inheritdoc />
    public string Id => ModuleId;

    /// <inheritdoc />
    public string DisplayName => "Now Playing";

    /// <inheritdoc />
    public string Description => "Shows what's playing and controls it from the keyboard or by voice.";

    /// <inheritdoc />
    public IReadOnlyList<ICoveCommand> Commands { get; }

    /// <inheritdoc />
    public async Task EnableAsync(CancellationToken cancellationToken)
    {
        var source = _createSource();
        var tracker = new NowPlayingTracker(source, _bus);
        try
        {
            await tracker.StartAsync(cancellationToken);
        }
        catch
        {
            // Didn't start: release what we made, then let the module loader log and disable us.
            tracker.Dispose();
            source.Dispose();
            throw;
        }

        _source = source;
        _tracker = tracker;
    }

    /// <inheritdoc />
    public Task DisableAsync()
    {
        // Tracker first, so it stops listening before the source it listens to goes away.
        _tracker?.Dispose();
        _source?.Dispose();
        _tracker = null;
        _source = null;
        return Task.CompletedTask;
    }
}
