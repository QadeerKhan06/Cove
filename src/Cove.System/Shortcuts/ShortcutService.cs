using Cove.Core.Contracts;
using Serilog;

namespace Cove.SystemModules.Shortcuts;

/// <summary>
/// Cove's <see cref="IShortcutService"/>: global shortcuts with the user's keys from Settings, conflict
/// reporting, and re-registering when the user changes a shortcut.
/// </summary>
/// <remarks>
/// <para>
/// Use on the UI thread. Windows ties a hotkey to the thread that owns its window, so registering from
/// another thread would fail.
/// </para>
/// <para>
/// A conflict publishes <see cref="CoveEventTypes.ShortcutConflict"/> with the shortcut's name (string)
/// as its data, and adds the name to <see cref="ShortcutSettings.Conflicts"/>.
/// </para>
/// </remarks>
public sealed class ShortcutService : IShortcutService, IDisposable
{
    private const string SourceId = "shortcuts";

    private readonly IHotKeyRegistrar _registrar;
    private readonly ISettingsStore _settings;
    private readonly IEventBus _bus;
    private readonly IDisposable _settingsSubscription;
    private readonly Dictionary<string, Entry> _entries = new();
    private bool _disposed;

    /// <summary>Creates the service. Dispose it when Cove quits to release every shortcut.</summary>
    public ShortcutService(IHotKeyRegistrar registrar, ISettingsStore settings, IEventBus bus)
    {
        ArgumentNullException.ThrowIfNull(registrar);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(bus);
        _registrar = registrar;
        _settings = settings;
        _bus = bus;
        _settingsSubscription = bus.Subscribe(CoveEventTypes.SettingsChanged, OnSettingsChanged);
    }

    /// <inheritdoc />
    public IDisposable Register(string name, string defaultKeys, Action action)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(action);
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!KeyCombination.TryParse(defaultKeys, out var defaults))
        {
            throw new ArgumentException($"\"{defaultKeys}\" isn't a valid shortcut. Use something like \"Ctrl+Alt+D\".", nameof(defaultKeys));
        }

        if (_entries.ContainsKey(name))
        {
            throw new ArgumentException($"A shortcut called \"{name}\" is already registered.", nameof(name));
        }

        var entry = new Entry(name, defaults, action);
        _entries.Add(name, entry);
        Apply(entry, ChosenKeys(entry, _settings.Get<ShortcutSettings>(ShortcutSettings.SectionId)));

        return new Registration(() => Unregister(name));
    }

    /// <summary>Releases every shortcut and stops listening for Settings changes.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _settingsSubscription.Dispose();
        foreach (var entry in _entries.Values)
        {
            entry.Registration?.Dispose();
        }

        _entries.Clear();
    }

    // The user's keys for this shortcut, or its default when they haven't picked any (or picked bad ones).
    private static KeyCombination ChosenKeys(Entry entry, ShortcutSettings settings)
    {
        if (!settings.Keys.TryGetValue(entry.Name, out string? text))
        {
            return entry.DefaultKeys;
        }

        if (KeyCombination.TryParse(text, out var chosen))
        {
            return chosen;
        }

        Log.Warning("Shortcut {Name} has unreadable keys {Keys} in settings; using the default", entry.Name, text);
        return entry.DefaultKeys;
    }

    // Releases the entry's current keys (if any) and tries to register the new ones.
    private void Apply(Entry entry, KeyCombination keys)
    {
        entry.Registration?.Dispose();
        entry.Keys = keys;
        entry.Registration = _registrar.TryRegister(keys, entry.Action);

        if (entry.Registration is null)
        {
            Log.Warning("Shortcut {Name} couldn't use {Keys}: another app owns them", entry.Name, keys);
            PublishConflict(entry.Name, keys);
            MarkConflict(entry.Name, isConflict: true);
        }
        else
        {
            MarkConflict(entry.Name, isConflict: false);
        }
    }

    private void PublishConflict(string name, KeyCombination keys)
    {
        // JobFailed priority: like a failure, the user has to act, so it also shows during quiet time.
        // The contract has no shortcut-specific priority yet.
        _bus.Publish(new CoveEvent(
            CoveEventTypes.ShortcutConflict,
            SourceId,
            AlertPriority.JobFailed,
            $"{keys} is used by another app. Change it in Settings → Shortcuts.",
            name));
    }

    // Adds or removes the name from the saved conflict list; saves only if something changed, so a
    // save (and the SettingsChanged event it causes) doesn't loop back here forever.
    private void MarkConflict(string name, bool isConflict)
    {
        var settings = _settings.Get<ShortcutSettings>(ShortcutSettings.SectionId);
        bool changed;
        if (isConflict)
        {
            changed = !settings.Conflicts.Contains(name);
            if (changed)
            {
                settings.Conflicts.Add(name);
            }
        }
        else
        {
            changed = settings.Conflicts.Remove(name);
        }

        if (changed)
        {
            _settings.Save(ShortcutSettings.SectionId, settings);
        }
    }

    // Runs on the UI thread (the bus delivers there). Re-registers only shortcuts whose keys changed,
    // so saving the conflict list doesn't re-register everything.
    private void OnSettingsChanged(CoveEvent coveEvent)
    {
        if (_disposed || coveEvent.GetData<string>() != ShortcutSettings.SectionId)
        {
            return;
        }

        var settings = _settings.Get<ShortcutSettings>(ShortcutSettings.SectionId);
        foreach (var entry in _entries.Values.ToList())
        {
            var keys = ChosenKeys(entry, settings);
            if (keys != entry.Keys)
            {
                Log.Information("Shortcut {Name} changed from {Old} to {New}", entry.Name, entry.Keys, keys);
                Apply(entry, keys);
            }
        }
    }

    private void Unregister(string name)
    {
        if (_entries.Remove(name, out var entry))
        {
            entry.Registration?.Dispose();
        }
    }

    private sealed class Entry(string name, KeyCombination defaultKeys, Action action)
    {
        public string Name { get; } = name;

        public KeyCombination DefaultKeys { get; } = defaultKeys;

        public Action Action { get; } = action;

        // The keys in use (or tried, when they conflict) and their registration (null when conflicting).
        public KeyCombination? Keys { get; set; }

        public IDisposable? Registration { get; set; }
    }

    private sealed class Registration(Action onDispose) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                onDispose();
            }
        }
    }
}
