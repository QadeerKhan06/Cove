using Cove.Core.Contracts;
using Serilog;

namespace Cove.SystemModules.Media;

/// <summary>
/// Watches the media source and publishes song and playback changes on the event bus.
/// </summary>
public sealed class NowPlayingTracker : IDisposable
{
    private const string SourceId = "media";

    private readonly IMediaSessionSource _source;
    private readonly IEventBus _bus;

    // Change events can arrive close together; this makes sure they're checked one at a time,
    // so two checks never compare against the same "last" snapshot at once.
    private readonly SemaphoreSlim _gate = new(1, 1);

    private MediaSnapshot? _last;

    /// <summary>Creates a tracker that reads from <paramref name="source"/> and publishes on <paramref name="bus"/>.</summary>
    public NowPlayingTracker(IMediaSessionSource source, IEventBus bus)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(bus);
        _source = source;
        _bus = bus;
    }

    /// <summary>
    /// Starts watching: listens for changes, connects to Windows, then reads what's playing right now.
    /// </summary>
    /// <param name="cancellationToken">Cancelled if Cove is quitting while this is still starting.</param>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        // Subscribe first, so a change that happens right after connecting isn't missed.
        _source.Changed += OnSourceChanged;
        await _source.StartAsync(cancellationToken);
        await CheckAsync();
    }

    /// <summary>Stops listening for changes. The source itself is disposed by whoever created it.</summary>
    public void Dispose()
    {
        _source.Changed -= OnSourceChanged;
        _gate.Dispose();
    }

    // Event handlers must be async void, so an exception here would crash Cove.
    // Catch it and log instead (CLAUDE.md 10.2).
    private async void OnSourceChanged(object? sender, EventArgs e)
    {
        try
        {
            await CheckAsync();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Couldn't read the media session");
        }
    }

    // Reads what's playing now, compares it with last time, and publishes what changed.
    private async Task CheckAsync()
    {
        // One check at a time (see _gate).
        await _gate.WaitAsync();
        try
        {
            MediaSnapshot? current = await _source.ReadCurrentAsync();
            MediaSnapshot? previous = _last;
            _last = current;

            if (current is null)
            {
                // No player open. Nothing to publish, and because _last is now null,
                // the next song that starts will count as new.
                return;
            }

            if (IsNewSong(previous?.Song, current.Song))
            {
                PublishSongChanged(current.Song);
            }

            if (previous is null || previous.IsPlaying != current.IsPlaying)
            {
                PublishPlaybackChanged(current);
            }
        }
        finally
        {
            // Always let the next check in, even if reading failed.
            _gate.Release();
        }
    }

    private void PublishSongChanged(SongInfo song)
    {
        // "Title · Artist", or just the title when the player gives no artist.
        string message = string.IsNullOrEmpty(song.Artist) ? song.Title : $"{song.Title} · {song.Artist}";

        // This log line is what the card's done-when checks.
        Log.Information("Song changed: {Title}", song.Title);
        _bus.Publish(new CoveEvent(CoveEventTypes.SongChanged, SourceId, AlertPriority.SongChanged, message, song));
    }

    private void PublishPlaybackChanged(MediaSnapshot current)
    {
        var playback = new PlaybackInfo(current.IsPlaying, current.Song.SourceAppId);

        // No Message: play/pause updates Peek and the Now Playing panel, but never shows an Alert.
        _bus.Publish(new CoveEvent(CoveEventTypes.PlaybackChanged, SourceId, AlertPriority.SongChanged, null, playback));
    }

    // True when current is a different song from previous. Pausing or resuming is NOT a new song.
    // Compares title, artist and app only. Not AlbumArt: it's a byte[], and players often send the
    // same song again a moment later once the picture has loaded, which would look like a "new" song.
    private static bool IsNewSong(SongInfo? previous, SongInfo current)
    {
        if (previous is null)
        {
            // Nothing was playing before, so anything playing now is new.
            return true;
        }

        bool sameSong = previous.Title == current.Title
            && previous.Artist == current.Artist
            && previous.SourceAppId == current.SourceAppId;

        return !sameSong;
    }
}