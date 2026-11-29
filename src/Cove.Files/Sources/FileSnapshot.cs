using System.IO;

namespace Cove.Files.Sources;

/// <summary>What <see cref="IFileProbe"/> reads about a file, without opening it.</summary>
/// <param name="Size">The file's size in bytes.</param>
/// <param name="Attributes">The file's attributes, e.g. hidden, or cloud-only in OneDrive.</param>
public sealed record FileSnapshot(long Size, FileAttributes Attributes)
{
    // Not in .NET's FileAttributes; values from Microsoft's "File Attribute Constants" (winnt.h).
    // OneDrive marks cloud-only files with these: opening one makes OneDrive download it.
    private const FileAttributes RecallOnOpen = (FileAttributes)0x0004_0000;
    private const FileAttributes RecallOnDataAccess = (FileAttributes)0x0040_0000;

    /// <summary>Hidden or system, such as desktop.ini. Never a download.</summary>
    public bool IsHiddenOrSystem => (Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0;

    /// <summary>A cloud-only file (OneDrive Files On-Demand): its content isn't on this PC.</summary>
    public bool IsCloudOnly => (Attributes & (FileAttributes.Offline | RecallOnOpen | RecallOnDataAccess)) != 0;
}
