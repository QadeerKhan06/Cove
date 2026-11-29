namespace Cove.Files.Sources;

/// <summary>
/// Reports new files once they've finished arriving: a <see cref="FolderWatcher"/>, or a fake in tests.
/// </summary>
public interface IArrivalSource : IDisposable
{
    /// <summary>A new file has finished arriving. Raised once per file, with its full path, on a background thread.</summary>
    event EventHandler<string>? Arrived;
}
