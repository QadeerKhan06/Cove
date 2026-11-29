using System.Collections.Concurrent;
using System.IO;
using Cove.Files.Jobs;
using Cove.Files.Sources;

namespace Cove.Tests.Files.Sources;

/// <summary>
/// The watcher on a real folder, with real files and the real clock, so each test takes a second or
/// three. The rules themselves are tested quickly in <see cref="ArrivalTrackerTests"/>.
/// </summary>
public sealed class FolderWatcherTests : IDisposable
{
    // A finished file arrives after about 1.25 s; the rest is room for a slow build machine.
    private static readonly TimeSpan ArrivalWait = TimeSpan.FromSeconds(10);

    // How long to wait before deciding that nothing arrived.
    private static readonly TimeSpan QuietWait = TimeSpan.FromSeconds(3);

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "cove-watcher-" + Guid.NewGuid().ToString("N"));
    private readonly BlockingCollection<string> _arrived = new();
    private readonly FolderWatcher _watcher;

    public FolderWatcherTests()
    {
        Directory.CreateDirectory(_folder);
        _watcher = new FolderWatcher(_folder, new FileProbe());
        _watcher.Arrived += (_, path) => _arrived.Add(path);
    }

    public void Dispose()
    {
        _watcher.Dispose();
        _arrived.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void FileSavedIntoTheFolder_Arrives()
    {
        var photo = Path.Combine(_folder, "IMG_2041.heic");

        File.WriteAllBytes(photo, new byte[1024]);

        Assert.True(_arrived.TryTake(out var arrived, ArrivalWait));
        Assert.Equal(photo, arrived);
    }

    [Fact]
    public void BrowserRenamingAFinishedDownload_Arrives()
    {
        var inProgress = Path.Combine(_folder, "report.pdf.crdownload");
        var finished = Path.Combine(_folder, "report.pdf");

        File.WriteAllBytes(inProgress, new byte[1024]);
        File.Move(inProgress, finished);

        Assert.True(_arrived.TryTake(out var arrived, ArrivalWait));
        Assert.Equal(finished, arrived);
    }

    [Fact]
    public void CovesOwnOutput_DoesNotArrive()
    {
        // As Convert saves "IMG_2041.jpg" next to its original in Downloads.
        using var output = SafeOutputFile.Create(Path.Combine(_folder, "IMG_2041.heic"), ".jpg");
        File.WriteAllBytes(output.TempPath, new byte[1024]);
        output.Commit();

        Assert.False(_arrived.TryTake(out _, QuietWait));
    }
}
