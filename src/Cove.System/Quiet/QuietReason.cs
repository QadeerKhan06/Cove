namespace Cove.SystemModules.Quiet;

/// <summary>Why it's quiet time right now, or <see cref="None"/> when it isn't.</summary>
public enum QuietReason
{
    /// <summary>Not quiet: alerts show as normal.</summary>
    None,

    /// <summary>An app is fullscreen, e.g. a YouTube video in fullscreen.</summary>
    FullscreenApp,

    /// <summary>A fullscreen game (Direct3D exclusive fullscreen).</summary>
    Game,

    /// <summary>Windows presentation mode, e.g. a slideshow.</summary>
    Presentation,
}
