using System.IO;
using System.Runtime.InteropServices;
using Cove.Core.Contracts;
using Serilog;
using Windows.Foundation;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace Cove.SystemModules.Media;

/// <summary>
/// The real <see cref="IMediaSessionSource"/>: reads what's playing from Windows' media session manager
/// (the same players shown in the Windows volume flyout: Spotify, browser tabs, VLC…).
/// </summary>
/// <remarks>
/// <para>
/// Windows API: <c>GlobalSystemMediaTransportControlsSessionManager</c> in <c>Windows.Media.Control</c>.
/// It has one "current" session (the player Windows thinks you care about). We watch the manager for the
/// current session changing, and the current session for song and play/pause changes.
/// </para>
/// <para>
/// Players come and go at any time, so every read handles "no player" and "the player just closed".
/// Windows raises these events on background threads.
/// </para>
/// </remarks>
public sealed class WindowsMediaSessionSource : IMediaSessionSource
{
    // Album art bigger than this is skipped. Thumbnails are normally well under 1 MB; the cap stops a
    // misbehaving player from making Cove hold a huge image in memory.
    private const long MaxAlbumArtBytes = 5 * 1024 * 1024;

    // Guards _manager, _session and _disposed: Windows events can arrive on any thread.
    private readonly object _lock = new();
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _session;
    private bool _disposed;

    /// <inheritdoc />
    public event EventHandler? Changed;

    /// <inheritdoc />
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask(cancellationToken);

        lock (_lock)
        {
            if (_disposed)
            {
                // Turned off while we were waiting for Windows.
                return;
            }

            _manager = manager;
            _manager.CurrentSessionChanged += OnCurrentSessionChanged;
            WatchSession(_manager.GetCurrentSession());
        }
    }

    /// <inheritdoc />
    public async Task<MediaSnapshot?> ReadCurrentAsync()
    {
        GlobalSystemMediaTransportControlsSession? session;
        lock (_lock)
        {
            session = _session;
        }

        if (session is null)
        {
            return null;
        }

        try
        {
            var properties = await session.TryGetMediaPropertiesAsync().AsTask();

            // Some players briefly report an empty title while switching tracks. Treat that as
            // "nothing playing" rather than publishing a blank song; the real one follows a moment later.
            if (properties is null || string.IsNullOrWhiteSpace(properties.Title))
            {
                return null;
            }

            byte[]? albumArt = await ReadAlbumArtAsync(properties.Thumbnail);
            var song = new SongInfo(properties.Title, properties.Artist ?? string.Empty, albumArt, session.SourceAppUserModelId);
            bool isPlaying = session.GetPlaybackInfo()?.PlaybackStatus
                == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

            return new MediaSnapshot(song, isPlaying);
        }
        catch (COMException ex)
        {
            // The player closed while we were reading it. Report "nothing playing"; if another player
            // takes over, Windows raises CurrentSessionChanged and we read again.
            Log.Debug(ex, "Media session went away while reading it");
            return null;
        }
    }

    /// <inheritdoc />
    public Task<bool> PlayAsync() => ControlAsync(session => session.TryPlayAsync());

    /// <inheritdoc />
    public Task<bool> PauseAsync() => ControlAsync(session => session.TryPauseAsync());

    /// <inheritdoc />
    public Task<bool> NextAsync() => ControlAsync(session => session.TrySkipNextAsync());

    /// <inheritdoc />
    public Task<bool> PreviousAsync() => ControlAsync(session => session.TrySkipPreviousAsync());

    /// <inheritdoc />
    // Windows wants the position in ticks (units of 100 nanoseconds), which is what TimeSpan.Ticks gives.
    public Task<bool> SeekAsync(TimeSpan position) =>
        ControlAsync(session => session.TryChangePlaybackPositionAsync(position.Ticks));

    /// <summary>Stops listening to Windows.</summary>
    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (_manager is not null)
            {
                _manager.CurrentSessionChanged -= OnCurrentSessionChanged;
                _manager = null;
            }

            WatchSession(null);
        }
    }

    // Moves our subscriptions from the old current session to the new one (or to none).
    // Call only while holding _lock.
    private void WatchSession(GlobalSystemMediaTransportControlsSession? session)
    {
        if (_session is not null)
        {
            _session.MediaPropertiesChanged -= OnMediaPropertiesChanged;
            _session.PlaybackInfoChanged -= OnPlaybackInfoChanged;
        }

        _session = session;

        if (_session is not null)
        {
            _session.MediaPropertiesChanged += OnMediaPropertiesChanged;
            _session.PlaybackInfoChanged += OnPlaybackInfoChanged;
        }
    }

    private void OnCurrentSessionChanged(
        GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs args)
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            WatchSession(sender.GetCurrentSession());
        }

        RaiseChanged();
    }

    private void OnMediaPropertiesChanged(
        GlobalSystemMediaTransportControlsSession sender, MediaPropertiesChangedEventArgs args) => RaiseChanged();

    private void OnPlaybackInfoChanged(
        GlobalSystemMediaTransportControlsSession sender, PlaybackInfoChangedEventArgs args) => RaiseChanged();

    private void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

    // Sends one control to the current player. Windows' Try… methods answer true or false
    // themselves; we add false for "no player" and for "the player closed while we asked".
    private async Task<bool> ControlAsync(
        Func<GlobalSystemMediaTransportControlsSession, IAsyncOperation<bool>> control)
    {
        GlobalSystemMediaTransportControlsSession? session;
        lock (_lock)
        {
            session = _session;
        }

        if (session is null)
        {
            return false;
        }

        try
        {
            return await control(session).AsTask();
        }
        catch (COMException ex)
        {
            Log.Debug(ex, "Media session went away while sending a control");
            return false;
        }
    }

    private static async Task<byte[]?> ReadAlbumArtAsync(IRandomAccessStreamReference? thumbnail)
    {
        if (thumbnail is null)
        {
            return null;
        }

        try
        {
            using IRandomAccessStreamWithContentType stream = await thumbnail.OpenReadAsync().AsTask();
            if (stream.Size == 0 || stream.Size > MaxAlbumArtBytes)
            {
                return null;
            }

            using var memory = new MemoryStream();
            await stream.AsStreamForRead().CopyToAsync(memory);
            return memory.ToArray();
        }
        catch (Exception ex) when (ex is COMException or IOException)
        {
            // Missing art isn't worth failing the whole read: show the song without a picture.
            Log.Warning(ex, "Couldn't read album art");
            return null;
        }
    }
}
