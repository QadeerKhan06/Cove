using System.Collections.Concurrent;
using System.IO;
using Cove.Files.Sources;
using Cove.Tests.TestSupport;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Cove.Tests.Files.Sources;

public sealed class ArrivalTrackerTests : IDisposable
{
    // Paths are only names here: the fake probe stands in for the disk.
    private const string Downloads = @"C:\Users\Test\Downloads";

    private readonly ManualTimeProvider _time = new();
    private readonly FakeFileProbe _files = new();
    private readonly CapturingSink _logSink = new();
    private readonly Logger _logger;
    private readonly ArrivalTracker _tracker;
    private readonly List<string> _arrived = new();

    public ArrivalTrackerTests()
    {
        _logger = new LoggerConfiguration().MinimumLevel.Debug().WriteTo.Sink(_logSink).CreateLogger();
        _tracker = new ArrivalTracker(_files, _time, _logger);
        _tracker.Arrived += (_, path) => _arrived.Add(path);
    }

    public void Dispose()
    {
        _tracker.Dispose();
        _logger.Dispose();
    }

    [Fact]
    public void NewFile_ArrivesOnceItsSizeHasStayedTheSameForOneSecond()
    {
        var photo = InDownloads("photo.heic");
        _files.Write(photo, 2_000_000);
        _tracker.NoticeCreated(photo);

        // The first check, a quarter second in, starts the one-second countdown.
        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Empty(_arrived);

        _time.Advance(ArrivalTracker.CheckInterval);
        Assert.Equal(new[] { photo }, _arrived);
    }

    [Fact]
    public void GrowingFile_ArrivesOnlyAfterItStopsGrowing()
    {
        var video = InDownloads("clip.mp4");
        _files.Write(video, 1_000);
        _tracker.NoticeCreated(video);

        for (var step = 1; step <= 8; step++)
        {
            _time.Advance(TimeSpan.FromMilliseconds(500));
            _files.Write(video, 1_000 + (step * 1_000_000));
        }

        Assert.Empty(_arrived);

        WaitLongEnough();
        Assert.Equal(new[] { video }, _arrived);
    }

    [Fact]
    public void FileStillBeingWritten_WaitsUntilItCanBeOpened()
    {
        var zip = InDownloads("big.zip");
        _files.Write(zip, 100_000_000);
        _files.Lock(zip);
        _tracker.NoticeCreated(zip);

        _time.Advance(TimeSpan.FromSeconds(5));
        Assert.Empty(_arrived);

        _files.Unlock(zip);
        _time.Advance(ArrivalTracker.CheckInterval);
        Assert.Equal(new[] { zip }, _arrived);
    }

    [Theory]
    [InlineData("photo.heic.crdownload")] // Chrome and Edge, in progress
    [InlineData("Unconfirmed 123456.crdownload")]
    [InlineData("photo.heic.part")] // Firefox, in progress
    [InlineData("~WRL0001.tmp")]
    [InlineData("photo.cove-partial-1a2b3c4d.jpg")] // Cove writing its own output
    public void InProgressAndTemporaryFiles_AreIgnored(string name)
    {
        var path = InDownloads(name);
        _files.Write(path, 1_000);

        _tracker.NoticeCreated(path);
        WaitLongEnough();

        Assert.Empty(_arrived);
    }

    [Theory]
    [InlineData("photo.heic.crdownload")] // Chrome and Edge
    [InlineData("photo.heic.part")] // Firefox
    public void BrowserFinishingADownload_Arrives(string inProgressName)
    {
        var photo = InDownloads("photo.heic");
        _files.Write(photo, 2_000_000);

        _tracker.NoticeRenamed(InDownloads(inProgressName), photo);
        WaitLongEnough();

        Assert.Equal(new[] { photo }, _arrived);
    }

    [Theory]
    [InlineData("photo.cove-partial-1a2b3c4d.jpg", "photo.jpg")] // Cove's own output (Convert)
    [InlineData("~WRL0001.tmp", "Essay.docx")] // Word saving a document
    [InlineData("old name.pdf", "new name.pdf")] // renamed in Explorer
    public void OtherRenames_AreNotDownloads(string oldName, string newName)
    {
        var path = InDownloads(newName);
        _files.Write(path, 1_000);

        _tracker.NoticeRenamed(InDownloads(oldName), path);
        WaitLongEnough();

        Assert.Empty(_arrived);
    }

    [Fact]
    public void EmptyPlaceholder_WaitsForItsContent()
    {
        // Firefox creates the final name empty while it downloads into a .part file.
        var photo = InDownloads("photo.heic");
        _files.Write(photo, 0);
        _tracker.NoticeCreated(photo);

        _time.Advance(TimeSpan.FromSeconds(5));
        Assert.Empty(_arrived);

        _files.Write(photo, 2_000_000);
        WaitLongEnough();
        Assert.Equal(new[] { photo }, _arrived);
    }

    [Fact]
    public void HiddenOrSystemFile_IsIgnored()
    {
        var settings = InDownloads("desktop.ini");
        _files.Write(settings, 200, FileAttributes.Hidden | FileAttributes.System);

        _tracker.NoticeCreated(settings);
        WaitLongEnough();

        Assert.Empty(_arrived);
    }

    [Fact]
    public void FolderOrDeletedFile_IsDropped_AndTheTimerStops()
    {
        // The fake probe knows no such file, as for a folder or a file deleted straight away.
        _tracker.NoticeCreated(InDownloads("extracted"));

        WaitLongEnough();

        Assert.Empty(_arrived);
        Assert.Equal(0, _time.ActiveTimerCount);
    }

    [Theory]
    [InlineData(FileAttributes.Offline)]
    [InlineData((FileAttributes)0x0004_0000)] // RecallOnOpen
    [InlineData((FileAttributes)0x0040_0000)] // RecallOnDataAccess
    public void CloudOnlyFile_ArrivesBySizeAlone_WithoutBeingOpened(FileAttributes cloudOnly)
    {
        // Opening it would make OneDrive download it.
        var photo = InDownloads("photo.heic");
        _files.Write(photo, 2_000_000, cloudOnly);

        _tracker.NoticeCreated(photo);
        WaitLongEnough();

        Assert.Equal(new[] { photo }, _arrived);
        Assert.Empty(_files.Opened);
    }

    [Fact]
    public void FileStillLockedAfterTenMinutes_IsDropped_AndLogged()
    {
        var stream = InDownloads("recording.ts");
        _files.Write(stream, 1_000);
        _files.Lock(stream);
        _tracker.NoticeCreated(stream);

        _time.Advance(ArrivalTracker.GiveUpAfter + TimeSpan.FromSeconds(1));
        _files.Unlock(stream);
        WaitLongEnough();

        Assert.Empty(_arrived);
        Assert.Contains(_logSink.Events, e => e.Level == LogEventLevel.Warning);
        Assert.Equal(0, _time.ActiveTimerCount);
    }

    [Fact]
    public void SameFileNoticedTwice_ArrivesOnce()
    {
        var photo = InDownloads("photo.heic");
        _files.Write(photo, 2_000_000);

        _tracker.NoticeCreated(photo);
        _tracker.NoticeCreated(photo);
        WaitLongEnough();

        Assert.Equal(new[] { photo }, _arrived);
    }

    [Fact]
    public void NoTimerRuns_WhileNothingIsWaiting()
    {
        Assert.Equal(0, _time.ActiveTimerCount);

        var photo = InDownloads("photo.heic");
        _files.Write(photo, 2_000_000);
        _tracker.NoticeCreated(photo);
        Assert.Equal(1, _time.ActiveTimerCount);

        WaitLongEnough();
        Assert.Equal(0, _time.ActiveTimerCount);
    }

    [Fact]
    public void AfterDispose_NothingArrives()
    {
        var photo = InDownloads("photo.heic");
        _files.Write(photo, 2_000_000);
        _tracker.NoticeCreated(photo);

        _tracker.Dispose();
        WaitLongEnough();

        Assert.Empty(_arrived);
    }

    private static string InDownloads(string name) => Path.Combine(Downloads, name);

    // Long enough for a file whose size doesn't change to arrive.
    private void WaitLongEnough() => _time.Advance(ArrivalTracker.StableTime + (ArrivalTracker.CheckInterval * 2));

    /// <summary>Stands in for the disk: sizes, attributes and locks are whatever the test sets.</summary>
    private sealed class FakeFileProbe : IFileProbe
    {
        private readonly Dictionary<string, FileSnapshot> _files = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _locked = new(StringComparer.OrdinalIgnoreCase);

        public List<string> Opened { get; } = new();

        public void Write(string path, long size, FileAttributes attributes = FileAttributes.Normal) =>
            _files[path] = new FileSnapshot(size, attributes);

        public void Lock(string path) => _locked.Add(path);

        public void Unlock(string path) => _locked.Remove(path);

        public FileSnapshot? Inspect(string path) => _files.GetValueOrDefault(path);

        public bool CanOpen(string path)
        {
            Opened.Add(path);
            return !_locked.Contains(path);
        }
    }

    /// <summary>Keeps every log event in memory so tests can check what was logged.</summary>
    private sealed class CapturingSink : ILogEventSink
    {
        public ConcurrentQueue<LogEvent> Events { get; } = new();

        public void Emit(LogEvent logEvent) => Events.Enqueue(logEvent);
    }
}
