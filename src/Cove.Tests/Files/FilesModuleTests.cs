using Cove.Core.Contracts;
using Cove.Files;
using Cove.Files.Sources;
using Cove.Tests.Files.Jobs;
using Cove.Tests.TestSupport;

namespace Cove.Tests.Files;

public sealed class FilesModuleTests : IAsyncLifetime
{
    // Paths are only names here: the fake folders stand in for the watched ones.
    private const string DownloadsFolder = @"C:\Users\Test\Downloads";
    private const string ScreenshotsFolder = @"C:\Users\Test\Pictures\Screenshots";

    private readonly RecordingEventBus _bus = new();
    private readonly ManualTimeProvider _time = new();
    private readonly FakeFolder _downloads = new();
    private readonly FakeFolder _screenshots = new();
    private bool _screenshotsFolderExists = true;
    private int _foldersLookedUp;
    private FilesModule _module = null!; // set in InitializeAsync, which xUnit runs before every test

    public async Task InitializeAsync()
    {
        _module = new FilesModule(_bus, FindFolders, Watch, _time);
        await _module.EnableAsync(CancellationToken.None);
    }

    public Task DisposeAsync() => _module.DisableAsync();

    [Fact]
    public void OneDownload_PublishesFileArrived_WithItsAlert_AfterAQuietGap()
    {
        _downloads.Arrive(@"C:\Users\Test\Downloads\IMG_2041.heic");

        _time.Advance(FilesModule.BurstGap - TimeSpan.FromMilliseconds(1));
        Assert.Empty(_bus.Events);

        _time.Advance(TimeSpan.FromMilliseconds(1));
        var arrived = Assert.Single(_bus.Events);
        Assert.Equal(CoveEventTypes.FileArrived, arrived.Type);
        Assert.Equal(FilesModule.ModuleId, arrived.Source);
        Assert.Equal(AlertPriority.DownloadFinished, arrived.Priority);
        Assert.Equal("IMG_2041.heic downloaded", arrived.Message);
        Assert.Equal(new FileArrival(@"C:\Users\Test\Downloads\IMG_2041.heic", FileArrivalKind.Download), arrived.Data);
    }

    [Fact]
    public void DownloadsArrivingTogether_GetOneEventEach_ButShareOneAlert()
    {
        _downloads.Arrive(@"C:\Users\Test\Downloads\photo1.jpg");
        _time.Advance(TimeSpan.FromMilliseconds(500));
        _downloads.Arrive(@"C:\Users\Test\Downloads\photo2.jpg");
        _time.Advance(TimeSpan.FromMilliseconds(500));
        _downloads.Arrive(@"C:\Users\Test\Downloads\photo3.jpg");

        _time.Advance(FilesModule.BurstGap);

        Assert.Equal(3, _bus.Events.Count);
        Assert.Equal(new string?[] { null, null, "3 files downloaded" }, _bus.Events.Select(e => e.Message));
        Assert.All(_bus.Events, e => Assert.Equal(CoveEventTypes.FileArrived, e.Type));
    }

    [Fact]
    public void DownloadsFarApart_EachGetTheirOwnAlert()
    {
        _downloads.Arrive(@"C:\Users\Test\Downloads\first.zip");
        _time.Advance(TimeSpan.FromSeconds(3));
        _downloads.Arrive(@"C:\Users\Test\Downloads\second.zip");
        _time.Advance(TimeSpan.FromSeconds(3));

        Assert.Equal(new[] { "first.zip downloaded", "second.zip downloaded" }, _bus.Events.Select(e => e.Message));
    }

    [Fact]
    public void BurstThatKeepsGoing_StillAlertsTenSecondsAfterItsFirstDownload()
    {
        for (var second = 0; second < 15; second++)
        {
            _downloads.Arrive($@"C:\Users\Test\Downloads\file{second}.txt");
            _time.Advance(TimeSpan.FromSeconds(1));
        }

        // Files arrived at 0 s, 1 s, … 9 s; the 10 s limit ends the burst before the 11th.
        var firstAlert = _bus.Events.First(e => e.Message is not null);
        Assert.Equal("10 files downloaded", firstAlert.Message);
    }

    [Fact]
    public void Screenshot_PublishesStraightAway_WithoutAnAlert()
    {
        _screenshots.Arrive(@"C:\Users\Test\Pictures\Screenshots\Screenshot 2026-11-28.png");

        var arrived = Assert.Single(_bus.Events);
        Assert.Null(arrived.Message);
        Assert.Equal(AlertPriority.ScreenshotSaved, arrived.Priority);
        Assert.Equal(FileArrivalKind.Screenshot, arrived.GetData<FileArrival>()?.Kind);
    }

    [Fact]
    public async Task MissingScreenshotsFolder_DownloadsAreStillWatched()
    {
        await _module.DisableAsync();
        _screenshotsFolderExists = false;
        await _module.EnableAsync(CancellationToken.None);

        _downloads.Arrive(@"C:\Users\Test\Downloads\IMG_2041.heic");
        _time.Advance(FilesModule.BurstGap);

        Assert.Single(_bus.Events);
    }

    [Fact]
    public async Task TurningOff_StopsWatching_AndDropsABurstStillGathering()
    {
        _downloads.Arrive(@"C:\Users\Test\Downloads\IMG_2041.heic");

        await _module.DisableAsync();
        _time.Advance(FilesModule.BurstGap);

        Assert.Empty(_bus.Events);
        Assert.True(_downloads.Disposed);
        Assert.True(_screenshots.Disposed);
    }

    [Fact]
    public async Task TurningOnAgain_LooksForTheFoldersAgain()
    {
        await _module.DisableAsync();
        await _module.EnableAsync(CancellationToken.None);

        Assert.Equal(2, _foldersLookedUp);
    }

    private (string Downloads, string Screenshots) FindFolders()
    {
        _foldersLookedUp++;
        return (DownloadsFolder, ScreenshotsFolder);
    }

    private FakeFolder? Watch(string folder, FileArrivalKind kind) => kind switch
    {
        FileArrivalKind.Download when folder == DownloadsFolder => _downloads.Reset(),
        FileArrivalKind.Screenshot when folder == ScreenshotsFolder && _screenshotsFolderExists => _screenshots.Reset(),
        _ => null,
    };

    /// <summary>Stands in for a watched folder: the test says when a file arrives.</summary>
    private sealed class FakeFolder : IArrivalSource
    {
        public event EventHandler<string>? Arrived;

        public bool Disposed { get; private set; }

        public void Arrive(string path) => Arrived?.Invoke(this, path);

        public FakeFolder Reset()
        {
            Disposed = false;
            return this;
        }

        public void Dispose() => Disposed = true;
    }
}
