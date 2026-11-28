using Cove.Core.Contracts;
using Cove.SystemModules.Media;
using Cove.Tests.Files.Jobs;

namespace Cove.Tests.SystemModules.Media;

public sealed class NowPlayingTrackerTests : IDisposable
{
    private readonly FakeMediaSessionSource _source = new();
    private readonly RecordingEventBus _bus = new();
    private readonly NowPlayingTracker _tracker;

    public NowPlayingTrackerTests()
    {
        _tracker = new NowPlayingTracker(_source, _bus);
    }

    public void Dispose() => _tracker.Dispose();

    // ── Starting ──────────────────────────────────────────

    [Fact]
    public async Task Start_WithMusicPlaying_PublishesTheSongAndItsPlaybackState()
    {
        _source.SetInitial(Playing("Song A"));

        await _tracker.StartAsync(CancellationToken.None);

        Assert.True(_source.Started);
        var song = Assert.Single(Events(CoveEventTypes.SongChanged));
        Assert.Equal("Song A · Artist", song.Message);
        Assert.Equal("Song A", song.GetData<SongInfo>()?.Title);
        var playback = Assert.Single(Events(CoveEventTypes.PlaybackChanged));
        Assert.True(playback.GetData<PlaybackInfo>()?.IsPlaying);
    }

    [Fact]
    public async Task Start_WithNothingPlaying_PublishesNothing()
    {
        await _tracker.StartAsync(CancellationToken.None);

        Assert.Empty(_bus.Events);
    }

    // ── New songs ─────────────────────────────────────────

    [Fact]
    public async Task ADifferentSong_PublishesSongChanged()
    {
        _source.SetInitial(Playing("Song A"));
        await _tracker.StartAsync(CancellationToken.None);

        _source.ChangeTo(Playing("Song B"));

        Assert.Equal<string?>(["Song A", "Song B"], SongTitles());
    }

    [Fact]
    public async Task TheSameTitleInADifferentApp_IsANewSong()
    {
        _source.SetInitial(Playing("Song A", app: "Spotify.exe"));
        await _tracker.StartAsync(CancellationToken.None);

        _source.ChangeTo(Playing("Song A", app: "Chrome"));

        Assert.Equal(2, Events(CoveEventTypes.SongChanged).Count);
    }

    [Fact]
    public async Task AfterThePlayerCloses_TheSameSongCountsAsNewAgain()
    {
        _source.SetInitial(Playing("Song A"));
        await _tracker.StartAsync(CancellationToken.None);

        _source.ChangeTo(null);
        _source.ChangeTo(Playing("Song A"));

        Assert.Equal<string?>(["Song A", "Song A"], SongTitles());
    }

    [Fact]
    public async Task ASongWithNoArtist_ShowsJustTheTitle()
    {
        _source.SetInitial(Playing("Podcast episode", artist: ""));

        await _tracker.StartAsync(CancellationToken.None);

        Assert.Equal("Podcast episode", Assert.Single(Events(CoveEventTypes.SongChanged)).Message);
    }

    // ── Same song: no song alert ──────────────────────────

    [Fact]
    public async Task Pausing_PublishesOnlyPlaybackChanged_WithNoAlertText()
    {
        _source.SetInitial(Playing("Song A"));
        await _tracker.StartAsync(CancellationToken.None);

        _source.ChangeTo(Paused("Song A"));

        Assert.Single(Events(CoveEventTypes.SongChanged));               // only the one from Start
        var playback = Events(CoveEventTypes.PlaybackChanged);
        Assert.Equal(2, playback.Count);                                  // Start + pause
        Assert.False(playback[^1].GetData<PlaybackInfo>()?.IsPlaying);
        Assert.Null(playback[^1].Message);                                // never an Alert
    }

    [Fact]
    public async Task TheSameSongAgainWithAlbumArtLoaded_IsNotANewSong()
    {
        _source.SetInitial(Playing("Song A"));
        await _tracker.StartAsync(CancellationToken.None);

        _source.ChangeTo(Playing("Song A", art: [1, 2, 3]));

        Assert.Single(Events(CoveEventTypes.SongChanged));
    }

    [Fact]
    public async Task NothingDifferent_PublishesNothingNew()
    {
        _source.SetInitial(Playing("Song A"));
        await _tracker.StartAsync(CancellationToken.None);
        int countAfterStart = _bus.Events.Count;

        _source.ChangeTo(Playing("Song A"));

        Assert.Equal(countAfterStart, _bus.Events.Count);
    }

    // ── Stopping ──────────────────────────────────────────

    [Fact]
    public async Task Dispose_StopsListening()
    {
        await _tracker.StartAsync(CancellationToken.None);
        Assert.Equal(1, _source.ListenerCount);

        _tracker.Dispose();

        Assert.Equal(0, _source.ListenerCount);
    }

    // ── Helpers ───────────────────────────────────────────

    private static MediaSnapshot Playing(string title, string artist = "Artist", string app = "Spotify.exe", byte[]? art = null) =>
        new(new SongInfo(title, artist, art, app), IsPlaying: true);

    private static MediaSnapshot Paused(string title) =>
        new(new SongInfo(title, "Artist", null, "Spotify.exe"), IsPlaying: false);

    private List<CoveEvent> Events(string type) =>
        _bus.Events.Where(e => e.Type == type).ToList();

    private List<string?> SongTitles() =>
        Events(CoveEventTypes.SongChanged).Select(e => e.GetData<SongInfo>()?.Title).ToList();
}
