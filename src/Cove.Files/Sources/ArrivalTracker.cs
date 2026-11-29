using System.IO;
using Cove.Files.Jobs;
using Serilog;

namespace Cove.Files.Sources;

/// <summary>
/// Decides when a new file in a watched folder (Downloads, Screenshots) has finished arriving, and
/// reports each one once: when its size has stayed the same for <see cref="StableTime"/> and it can
/// be opened without anyone still writing it (card S-03, CLAUDE.md 11.4).
/// </summary>
/// <remarks>
/// <para>
/// Only new files count: ones that appear (<see cref="NoticeCreated"/>), or that a browser renames
/// from its in-progress name, such as "photo.heic.crdownload" (<see cref="NoticeRenamed"/>). A file
/// changed or renamed for any other reason isn't a download: a document saved in Downloads, a file
/// renamed in Explorer, or Cove's own output (written as "name.cove-partial-…", then renamed).
/// </para>
/// <para>
/// Skipped: in-progress and temporary files (.crdownload, .part, .tmp, Cove's partial files), hidden
/// and system files such as desktop.ini, folders, and files still changing after
/// <see cref="GiveUpAfter"/>. An empty file waits for content, because Firefox creates one as a
/// placeholder while it downloads. OneDrive cloud-only files are judged by size and attributes
/// alone, since opening one makes OneDrive download it.
/// </para>
/// <para>
/// Thread-safe: the folder watcher reports from background threads. <see cref="Arrived"/> is raised
/// on a timer thread. No timer runs while nothing is waiting.
/// </para>
/// </remarks>
public sealed class ArrivalTracker : IDisposable
{
    /// <summary>How long a file's size must stay the same (card S-03).</summary>
    public static readonly TimeSpan StableTime = TimeSpan.FromSeconds(1);

    /// <summary>How often waiting files are checked.</summary>
    public static readonly TimeSpan CheckInterval = TimeSpan.FromMilliseconds(250);

    /// <summary>A file still changing or locked after this long is dropped.</summary>
    public static readonly TimeSpan GiveUpAfter = TimeSpan.FromMinutes(10);

    // A browser's name for a download in progress; it renames the file when the download ends.
    private static readonly string[] InProgressExtensions = [".crdownload", ".part"];

    private readonly IFileProbe _probe;
    private readonly TimeProvider _time;
    private readonly ILogger? _logger;
    private readonly object _lock = new();
    private readonly Dictionary<string, Candidate> _waiting = new(StringComparer.OrdinalIgnoreCase);
    private ITimer? _timer;
    private bool _disposed;

    /// <param name="probe">Reads files. Pass a <see cref="FileProbe"/>; tests pass a fake.</param>
    /// <param name="time">The clock and timers. Leave it out for the real ones; tests pass a fake.</param>
    /// <param name="logger">Where problems are logged. Leave it out to use Cove's log.</param>
    public ArrivalTracker(IFileProbe probe, TimeProvider? time = null, ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(probe);
        _probe = probe;
        _time = time ?? TimeProvider.System;
        _logger = logger;
    }

    /// <summary>A new file has finished arriving. Raised once per file, with its full path.</summary>
    public event EventHandler<string>? Arrived;

    // Looked up each time rather than stored, so a tracker created before logging starts still logs.
    private ILogger Logger => _logger ?? Log.Logger;

    /// <summary>A file appeared in the folder.</summary>
    public void NoticeCreated(string path)
    {
        if (IsTemporary(path))
        {
            return;
        }

        lock (_lock)
        {
            if (_disposed || _waiting.ContainsKey(path))
            {
                return;
            }

            _waiting[path] = new Candidate(_time.GetUtcNow());
            _timer ??= _time.CreateTimer(_ => Check(), null, CheckInterval, CheckInterval);
        }
    }

    /// <summary>A file was renamed. Only a browser finishing a download makes it a new file.</summary>
    public void NoticeRenamed(string oldPath, string newPath)
    {
        if (IsInProgress(oldPath))
        {
            NoticeCreated(newPath);
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            _timer?.Dispose();
            _timer = null;
            _waiting.Clear();
        }
    }

    // .tmp is temporary for every program (CLAUDE.md 11.4); Cove's partial outputs are too.
    private static bool IsTemporary(string path) =>
        IsInProgress(path)
        || Path.GetExtension(path).Equals(".tmp", StringComparison.OrdinalIgnoreCase)
        || SafeOutputFile.IsTempPath(path);

    private static bool IsInProgress(string path) =>
        InProgressExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    private void Check()
    {
        var arrived = new List<string>();
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            var now = _time.GetUtcNow();
            foreach (var (path, candidate) in _waiting.ToList())
            {
                var outcome = Evaluate(path, candidate, now);
                if (outcome != Outcome.Wait)
                {
                    _waiting.Remove(path);
                }

                if (outcome == Outcome.Arrived)
                {
                    arrived.Add(path);
                }
            }

            if (_waiting.Count == 0)
            {
                _timer?.Dispose();
                _timer = null;
            }
        }

        // Outside the lock, so a handler can't hold up the folder watcher.
        foreach (var path in arrived)
        {
            Arrived?.Invoke(this, path);
        }
    }

    private Outcome Evaluate(string path, Candidate candidate, DateTimeOffset now)
    {
        var file = _probe.Inspect(path);
        if (file is null || file.IsHiddenOrSystem)
        {
            // Gone, a folder, or something like desktop.ini.
            return Outcome.Drop;
        }

        if (now - candidate.FirstSeen > GiveUpAfter)
        {
            // Only the extension: file names stay out of logs below Debug (CLAUDE.md 10.3).
            Logger.Warning(
                "A new {Extension} file was still changing or locked after {Minutes} min, so it was ignored",
                Path.GetExtension(path),
                GiveUpAfter.TotalMinutes);
            return Outcome.Drop;
        }

        if (file.Size != candidate.Size)
        {
            candidate.Size = file.Size;
            candidate.SizeSince = now;
            return Outcome.Wait;
        }

        // Still growing a moment ago, or an empty placeholder waiting for its content.
        if (now - candidate.SizeSince < StableTime || file.Size == 0)
        {
            return Outcome.Wait;
        }

        // Opening a cloud-only file makes OneDrive download it, so size and attributes have to do.
        return file.IsCloudOnly || _probe.CanOpen(path) ? Outcome.Arrived : Outcome.Wait;
    }

    private enum Outcome
    {
        Wait,
        Arrived,
        Drop,
    }

    private sealed class Candidate(DateTimeOffset firstSeen)
    {
        public DateTimeOffset FirstSeen { get; } = firstSeen;

        // -1 until the first check, so that check always starts the stable-size countdown.
        public long Size { get; set; } = -1;

        public DateTimeOffset SizeSince { get; set; } = firstSeen;
    }
}
