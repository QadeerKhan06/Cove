using Cove.SystemModules.Shortcuts;

namespace Cove.Tests.SystemModules.Shortcuts;

/// <summary>
/// Pretends to be Windows' hotkey list. Tests choose which keys are "taken by another app" and
/// can "press" registered keys.
/// </summary>
internal sealed class FakeHotKeyRegistrar : IHotKeyRegistrar
{
    private readonly Dictionary<KeyCombination, Action> _registered = new();

    /// <summary>Keys another app owns: registering them fails.</summary>
    public HashSet<KeyCombination> TakenByOtherApps { get; } = new();

    /// <summary>How many times registration was attempted (to check nothing re-registers needlessly).</summary>
    public int Attempts { get; private set; }

    /// <summary>The keys currently registered.</summary>
    public IReadOnlyCollection<KeyCombination> Registered => _registered.Keys;

    public IDisposable? TryRegister(KeyCombination keys, Action onPressed)
    {
        Attempts++;
        if (TakenByOtherApps.Contains(keys) || _registered.ContainsKey(keys))
        {
            return null;
        }

        _registered.Add(keys, onPressed);
        return new Release(() => _registered.Remove(keys));
    }

    /// <summary>Pretends the user pressed <paramref name="keys"/>. Returns false if nothing is registered for them.</summary>
    public bool Press(string keys)
    {
        if (!_registered.TryGetValue(KeyCombination.Parse(keys), out var action))
        {
            return false;
        }

        action();
        return true;
    }

    public void Dispose() => _registered.Clear();

    private sealed class Release(Action onDispose) : IDisposable
    {
        public void Dispose() => onDispose();
    }
}
