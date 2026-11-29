using System.IO;
using Microsoft.Win32;
using Serilog;
using Windows.Storage;

namespace Cove.Files.Sources;

/// <summary>
/// Finds the user's real Downloads and Screenshots folders, wherever they've been moved: into
/// OneDrive or onto another drive (card S-03). Each is looked up in order, moving on when a way fails:
/// Windows' UserDataPaths, then the folder's entry in the registry, then its usual location.
/// </summary>
public static class KnownFolders
{
    // HKCU, read only. Windows keeps each folder's location here, named by its known-folder id (see
    // KNOWNFOLDERID in Microsoft's docs). Microsoft doesn't document these names, so it's only the
    // second choice.
    private const string ShellFoldersKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders";
    private const string DownloadsValue = "{374DE290-123F-4565-9164-39C4925E467B}";
    private const string ScreenshotsValue = "{B7BEDE81-DF94-4682-A7D8-57A52620B86F}";
    private const string PicturesValue = "My Pictures";

    private const string ByUserDataPaths = "UserDataPaths";
    private const string ByRegistry = "the registry";

    /// <summary>The user's Downloads folder.</summary>
    public static string FindDownloads() => Find(
        "Downloads",
        [(ByUserDataPaths, () => UserDataPaths.GetDefault().Downloads), (ByRegistry, () => FromRegistry(DownloadsValue))],
        () => Path.Combine(UserProfile, "Downloads"));

    /// <summary>The user's Screenshots folder, where Win+PrtScn saves.</summary>
    public static string FindScreenshots() => Find(
        "Screenshots",
        [(ByUserDataPaths, () => UserDataPaths.GetDefault().Screenshots), (ByRegistry, () => FromRegistry(ScreenshotsValue))],
        () => Path.Combine(FindPictures(), "Screenshots"));

    /// <summary>
    /// Tries each way of finding a folder in turn and returns the first answer. A way that throws or
    /// finds nothing is skipped. If none works, logs a Warning and returns <paramref name="lastResort"/>'s answer.
    /// </summary>
    /// <param name="folderName">For the log, e.g. "Downloads". The path itself is logged at Debug only.</param>
    /// <param name="ways">Each way, with a short name for the log.</param>
    /// <param name="lastResort">The usual location, if nothing else works.</param>
    /// <param name="logger">Where it logs. Leave it out to use Cove's log; tests pass their own.</param>
    public static string Find(
        string folderName,
        IReadOnlyList<(string How, Func<string?> Find)> ways,
        Func<string> lastResort,
        ILogger? logger = null)
    {
        var log = logger ?? Log.Logger;
        foreach (var (how, find) in ways)
        {
            try
            {
                var path = find();
                if (!string.IsNullOrWhiteSpace(path))
                {
                    log.Information("Found the {Folder} folder through {How}", folderName, how);
                    log.Debug("The {Folder} folder is {Path}", folderName, path);
                    return path;
                }
            }
            catch (Exception ex)
            {
                // UserDataPaths may not work for an app installed without a package, and the registry
                // can be locked down. Either way, the next way gets a turn.
                log.Debug(ex, "Finding the {Folder} folder through {How} failed", folderName, how);
            }
        }

        log.Warning("Couldn't find where the {Folder} folder is, so its usual location is used", folderName);
        return lastResort();
    }

    private static string UserProfile => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    // The real Pictures folder, found the same way. Only needed when Screenshots can't be found.
    private static string FindPictures() => Find(
        "Pictures",
        [(ByUserDataPaths, () => UserDataPaths.GetDefault().Pictures), (ByRegistry, () => FromRegistry(PicturesValue))],
        () => Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) is { Length: > 0 } pictures
            ? pictures
            : Path.Combine(UserProfile, "Pictures"));

    // Values often hold "%USERPROFILE%\…", so environment variables are expanded.
    private static string? FromRegistry(string valueName)
    {
        using var key = Registry.CurrentUser.OpenSubKey(ShellFoldersKey);
        return key?.GetValue(valueName) is string value ? Environment.ExpandEnvironmentVariables(value) : null;
    }
}
