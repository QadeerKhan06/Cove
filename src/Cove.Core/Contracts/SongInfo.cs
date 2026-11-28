// DRAFT for S-01 review: needs approval from all three before merging.
namespace Cove.Core.Contracts;

/// <summary>
/// The song or video now playing. Event data for <see cref="CoveEventTypes.SongChanged"/>.
/// </summary>
/// <param name="Title">The track title, e.g. "Blinding Lights".</param>
/// <param name="Artist">The artist, e.g. "The Weeknd"; empty if the player doesn't say.</param>
/// <param name="AlbumArt">Image bytes (usually JPEG or PNG); null if there is none.</param>
/// <param name="SourceAppId">Which app is playing, e.g. "Spotify.exe" or a browser's id.</param>
/// <example>
/// <code>
/// var song = new SongInfo("Blinding Lights", "The Weeknd", null, "Spotify.exe");
/// </code>
/// </example>
public sealed record SongInfo(
    string Title,
    string Artist,
    byte[]? AlbumArt,
    string SourceAppId);
