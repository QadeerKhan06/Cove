using System.IO;
using Serilog;

namespace Cove.Files.Sources;

/// <summary>
/// Watches one folder (not its subfolders) for new files, and reports each once it has finished
/// arriving (<see cref="ArrivalTracker"/>). If Windows reports an error, such as too many changes at
/// once, it logs it and starts watching again.
/// </summary>
public sealed class FolderWatcher : IArrivalSource
{
    // The most Windows allows. A zip extracted into Downloads makes a burst of events, and a smaller
    // buffer could overflow and lose some.
    private const int BufferSize = 64 * 1024;

    private readonly string _folder;
    private readonly ArrivalTracker _tracker;
    private readonly object _lock = new();
    private FileSystemWatcher? _watcher;
    private bool _disposed;

    /// <param name="folder">The folder to watch. It must exist.</param>
    /// <param name="probe">Reads files. Pass a <see cref="FileProbe"/>.</param>
    /// <param name="time">The clock and timers. Leave it out for the real ones.</param>
    public FolderWatcher(string folder, IFileProbe probe, TimeProvider? time = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        _folder = folder;
        _tracker = new ArrivalTracker(probe, time);
        _tracker.Arrived += (_, path) => Arrived?.Invoke(this, path);
        _watcher = StartWatching();
    }

    /// <inheritdoc />
    public event EventHandler<string>? Arrived;

    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            _watcher?.Dispose();
            _watcher = null;
        }

        _tracker.Dispose();
    }

    private FileSystemWatcher StartWatching()
    {
        var watcher = new FileSystemWatcher(_folder)
        {
            IncludeSubdirectories = false,

            // File names only: the tracker checks sizes itself, and a changed file isn't a download.
            NotifyFilter = NotifyFilters.FileName,
            InternalBufferSize = BufferSize,
        };
        watcher.Created += (_, e) => _tracker.NoticeCreated(e.FullPath);
        watcher.Renamed += (_, e) => _tracker.NoticeRenamed(e.OldFullPath, e.FullPath);
        watcher.Error += OnError;
        watcher.EnableRaisingEvents = true;
        return watcher;
    }

    // Usually the buffer overflowing during a big burst. Files in that burst may be missed, but the
    // folder goes on being watched.
    private void OnError(object sender, ErrorEventArgs e)
    {
        Log.Warning("Watching a folder failed ({Error}), so it's being watched again", e.GetException().GetType().Name);
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _watcher?.Dispose();
            _watcher = null;
            try
            {
                _watcher = StartWatching();
            }
            catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
            {
                // For example, the folder was deleted. It stays unwatched until the module is turned off and on.
                Log.Error("Couldn't watch the folder again ({Error})", ex.GetType().Name);
            }
        }
    }
}
