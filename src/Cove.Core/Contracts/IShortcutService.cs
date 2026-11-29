// DRAFT for S-04 review: needs approval from all three before merging.
namespace Cove.Core.Contracts;

/// <summary>
/// Global shortcuts: key combinations that work from any app, such as Ctrl+Alt+D for the Files panel.
/// Modules register a named shortcut with its default keys; the user can change the keys in Settings.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>Keys are written as text, modifiers first, joined by "+": "Ctrl+Alt+D", "Ctrl+Alt+Space", "Ctrl+Shift+F5". At least one of Ctrl, Alt or Win is required.</description></item>
/// <item><description>If the user has chosen other keys for <c>name</c> in Settings, those are used instead of the default.</description></item>
/// <item><description>If another app already owns the keys, nothing is registered: a <see cref="CoveEventTypes.ShortcutConflict"/> event is published and the shortcut is marked as conflicting in Settings, so the user can pick other keys. Registration never throws for a taken combination.</description></item>
/// <item><description>When the user changes a shortcut in Settings, it is re-registered with the new keys automatically.</description></item>
/// <item><description><c>action</c> runs on the UI thread. Keep it quick: start slow work in the background.</description></item>
/// <item><description>Dispose the returned object in <see cref="IModule.DisableAsync"/> to release the keys.</description></item>
/// </list>
/// </remarks>
/// <example>
/// <code>
/// // In a module's EnableAsync:
/// _shortcut = shortcuts.Register("files", "Ctrl+Alt+D", () =&gt; panelHost.OpenPanel("files"));
///
/// // In DisableAsync:
/// _shortcut?.Dispose();
/// </code>
/// </example>
public interface IShortcutService
{
    /// <summary>
    /// Registers a global shortcut called <paramref name="name"/> that runs <paramref name="action"/>
    /// when its keys are pressed in any app.
    /// </summary>
    /// <param name="name">A stable, lowercase id that is unique across Cove, e.g. "files". Settings stores the user's keys under it.</param>
    /// <param name="defaultKeys">The keys to use until the user picks others, e.g. "Ctrl+Alt+D".</param>
    /// <param name="action">What to do when the keys are pressed. Runs on the UI thread.</param>
    /// <returns>Dispose it to unregister the shortcut and release the keys.</returns>
    /// <exception cref="ArgumentException"><paramref name="name"/> is already registered, or <paramref name="defaultKeys"/> isn't a valid combination.</exception>
    IDisposable Register(string name, string defaultKeys, Action action);
}
