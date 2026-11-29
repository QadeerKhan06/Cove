namespace Cove.Files.Sources;

/// <summary>
/// Looks at files for <see cref="ArrivalTracker"/>. <see cref="FileProbe"/> reads the real disk;
/// tests use a fake.
/// </summary>
public interface IFileProbe
{
    /// <summary>The file's size and attributes, or null if it's missing or is a folder.</summary>
    FileSnapshot? Inspect(string path);

    /// <summary>
    /// True if the file can be opened for reading while nobody else is writing to it, which means
    /// whatever was saving it has finished. Never call this on a cloud-only file.
    /// </summary>
    bool CanOpen(string path);
}
