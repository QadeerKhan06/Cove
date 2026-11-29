using System.Text.Json;
using Cove.Core.Contracts;

namespace Cove.Tests.SystemModules.Shortcuts;

/// <summary>
/// Settings kept in memory. Like the real store, Get returns a copy and Save publishes
/// <see cref="CoveEventTypes.SettingsChanged"/> with the section id.
/// </summary>
internal sealed class InMemorySettingsStore(IEventBus bus) : ISettingsStore
{
    private readonly Dictionary<string, string> _sections = new();

    /// <summary>How many times Save was called.</summary>
    public int SaveCount { get; private set; }

    public T Get<T>(string moduleId) where T : class, new() =>
        _sections.TryGetValue(moduleId, out string? json)
            ? JsonSerializer.Deserialize<T>(json) ?? new T()
            : new T();

    public void Save<T>(string moduleId, T value) where T : class, new()
    {
        SaveCount++;
        _sections[moduleId] = JsonSerializer.Serialize(value);
        bus.Publish(new CoveEvent(CoveEventTypes.SettingsChanged, "core", AlertPriority.FilesCopied, null, moduleId));
    }

    public void Reset(string moduleId)
    {
        _sections.Remove(moduleId);
        bus.Publish(new CoveEvent(CoveEventTypes.SettingsChanged, "core", AlertPriority.FilesCopied, null, moduleId));
    }
}
