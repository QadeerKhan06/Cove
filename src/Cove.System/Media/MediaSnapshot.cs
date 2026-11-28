using Cove.Core.Contracts;

namespace Cove.SystemModules.Media;

/// <summary>
/// One reading of what's playing right now, returned by <see cref="IMediaSessionSource.ReadCurrentAsync"/>.
/// </summary>
/// <param name="Song">The song or video details: title, artist, album art and which app.</param>
/// <param name="IsPlaying">True while playing; false when paused or stopped.</param>
public sealed record MediaSnapshot(SongInfo Song, bool IsPlaying);
