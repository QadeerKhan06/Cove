namespace Cove.SystemModules.Shortcuts;

/// <summary>
/// The default shortcuts from the spec (CLAUDE.md 9.4), by name. The Shortcuts page uses these for
/// "Reset to default"; each module still passes its own default when it calls
/// <c>IShortcutService.Register</c>.
/// </summary>
/// <remarks>Changing a default is a team decision (CLAUDE.md 2.1): record it in docs/decisions.md.</remarks>
public static class DefaultShortcuts
{
    /// <summary>Cove key Menu.</summary>
    public const string Menu = "Ctrl+Alt+Space";

    /// <summary>Files panel.</summary>
    public const string Files = "Ctrl+Alt+D";

    /// <summary>Media and Mixer.</summary>
    public const string Media = "Ctrl+Alt+M";

    /// <summary>Timer.</summary>
    public const string Timer = "Ctrl+Alt+T";

    /// <summary>Shelf (stretch).</summary>
    public const string Shelf = "Ctrl+Alt+S";

    /// <summary>Mute or unmute the mic.</summary>
    public const string MicMute = "Ctrl+Alt+A";

    /// <summary>Push-to-talk voice.</summary>
    public const string Voice = "Ctrl+Alt+V";

    /// <summary>Every default, keyed by the shortcut name modules register with.</summary>
    public static IReadOnlyDictionary<string, string> ByName { get; } = new Dictionary<string, string>
    {
        ["menu"] = Menu,
        ["files"] = Files,
        ["media"] = Media,
        ["timer"] = Timer,
        ["shelf"] = Shelf,
        ["mic"] = MicMute,
        ["voice"] = Voice,
    };
}
