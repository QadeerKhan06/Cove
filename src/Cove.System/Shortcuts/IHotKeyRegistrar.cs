namespace Cove.SystemModules.Shortcuts;

/// <summary>
/// Registers key combinations with Windows. A small interface so <see cref="ShortcutService"/> can be
/// tested with a fake that decides which keys are "taken by another app".
/// </summary>
public interface IHotKeyRegistrar : IDisposable
{
    /// <summary>
    /// Asks Windows to run <paramref name="onPressed"/> whenever <paramref name="keys"/> are pressed in any app.
    /// </summary>
    /// <returns>
    /// An object that releases the keys when disposed, or null if Windows refused because another app
    /// already owns <paramref name="keys"/>.
    /// </returns>
    IDisposable? TryRegister(KeyCombination keys, Action onPressed);
}
