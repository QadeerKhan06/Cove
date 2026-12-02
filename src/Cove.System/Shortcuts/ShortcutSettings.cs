namespace Cove.SystemModules.Shortcuts;

/// <summary>
/// The user's shortcut choices, saved through <c>ISettingsStore</c> under <see cref="SectionId"/>.
/// The Shortcuts page (S-09) edits <see cref="Keys"/> and shows <see cref="Conflicts"/>.
/// </summary>
/// <remarks>
/// Only shortcuts the user changed are stored in <see cref="Keys"/>. A shortcut with no entry uses its
/// module's default, so a changed default reaches everyone who never picked their own keys.
/// </remarks>
public sealed class ShortcutSettings
{
    /// <summary>The settings section these are saved under.</summary>
    public const string SectionId = "shortcuts";

    /// <summary>Shortcut name → the keys the user chose, e.g. "files" → "Ctrl+Shift+D".</summary>
    public Dictionary<string, string> Keys { get; set; } = new();

    /// <summary>Names of shortcuts whose keys are taken by another app, so they aren't working right now.</summary>
    public List<string> Conflicts { get; set; } = new();
}
