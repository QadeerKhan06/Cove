// DRAFT for S-01 review: needs approval from all three before merging.
namespace Cove.Core.Contracts;

/// <summary>
/// Whether the current player is playing or paused. Event data for <see cref="CoveEventTypes.PlaybackChanged"/>.
/// </summary>
/// <param name="IsPlaying">True while playing; false when paused or stopped.</param>
/// <param name="SourceAppId">Which app is playing, e.g. "Spotify.exe" or a browser's id.</param>
/// <example>
/// <code>
/// var playback = new PlaybackInfo(true, "Spotify.exe");
/// </code>
/// </example>
public sealed record PlaybackInfo(bool IsPlaying, string SourceAppId);
