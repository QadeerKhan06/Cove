using System.IO;

namespace Cove.Files.Sources;

/// <summary>Looks at files on the real disk for <see cref="ArrivalTracker"/>.</summary>
public sealed class FileProbe : IFileProbe
{
    /// <inheritdoc />
    public FileSnapshot? Inspect(string path)
    {
        try
        {
            // Reads only the file's metadata, so a cloud-only file stays in the cloud.
            var file = new FileInfo(path);
            return file.Exists ? new FileSnapshot(file.Length, file.Attributes) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public bool CanOpen(string path)
    {
        try
        {
            // FileShare.Read: this fails while another program still has the file open for writing.
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
