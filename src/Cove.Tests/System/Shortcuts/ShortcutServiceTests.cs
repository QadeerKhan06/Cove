using Cove.Core.Contracts;
using Cove.SystemModules.Shortcuts;
using Cove.Tests.Files.Jobs;

namespace Cove.Tests.SystemModules.Shortcuts;

public sealed class ShortcutServiceTests : IDisposable
{
    private readonly RecordingEventBus _bus = new();
    private readonly FakeHotKeyRegistrar _registrar = new();
    private readonly InMemorySettingsStore _settings;
    private readonly ShortcutService _service;
    private int _pressed;

    public ShortcutServiceTests()
    {
        _settings = new InMemorySettingsStore(_bus);
        _service = new ShortcutService(_registrar, _settings, _bus);
    }

    public void Dispose() => _service.Dispose();

    // ── Registering ───────────────────────────────────────

    [Fact]
    public void Register_UsesTheDefaultKeys_AndPressingThemRunsTheAction()
    {
        _service.Register("files", "Ctrl+Alt+D", OnPressed);

        Assert.True(_registrar.Press("Ctrl+Alt+D"));
        Assert.Equal(1, _pressed);
    }

    [Fact]
    public void Register_UsesTheKeysTheUserChose()
    {
        SaveUserKeys("files", "Ctrl+Shift+D");

        _service.Register("files", "Ctrl+Alt+D", OnPressed);

        Assert.True(_registrar.Press("Ctrl+Shift+D"));
        Assert.False(_registrar.Press("Ctrl+Alt+D"));
    }

    [Fact]
    public void UnreadableKeysInSettings_FallBackToTheDefault()
    {
        SaveUserKeys("files", "Banana");

        _service.Register("files", "Ctrl+Alt+D", OnPressed);

        Assert.True(_registrar.Press("Ctrl+Alt+D"));
    }

    [Fact]
    public void ANameUsedTwice_Throws()
    {
        _service.Register("files", "Ctrl+Alt+D", OnPressed);

        Assert.Throws<ArgumentException>(() => _service.Register("files", "Ctrl+Alt+F", OnPressed));
    }

    [Fact]
    public void AnInvalidDefault_Throws()
    {
        Assert.Throws<ArgumentException>(() => _service.Register("files", "Shift+D", OnPressed));
    }

    // ── Conflicts ─────────────────────────────────────────

    [Fact]
    public void TakenKeys_PublishAConflict_AndMarkItInSettings_WithoutThrowing()
    {
        _registrar.TakenByOtherApps.Add(KeyCombination.Parse("Ctrl+Alt+D"));

        _service.Register("files", "Ctrl+Alt+D", OnPressed);

        var conflict = Assert.Single(_bus.Events, e => e.Type == CoveEventTypes.ShortcutConflict);
        Assert.Equal("files", conflict.GetData<string>());
        Assert.Contains("Ctrl+Alt+D", conflict.Message);
        Assert.Contains("files", Saved().Conflicts);
        Assert.False(_registrar.Press("Ctrl+Alt+D"));
    }

    [Fact]
    public void MarkingAConflict_DoesNotTriggerAnotherRegistration()
    {
        _registrar.TakenByOtherApps.Add(KeyCombination.Parse("Ctrl+Alt+D"));

        _service.Register("files", "Ctrl+Alt+D", OnPressed);

        Assert.Equal(1, _registrar.Attempts);
    }

    [Fact]
    public void PickingNewKeysForAConflictingShortcut_RegistersThem_AndClearsTheConflict()
    {
        _registrar.TakenByOtherApps.Add(KeyCombination.Parse("Ctrl+Alt+D"));
        _service.Register("files", "Ctrl+Alt+D", OnPressed);

        SaveUserKeys("files", "Ctrl+Alt+F");

        Assert.True(_registrar.Press("Ctrl+Alt+F"));
        Assert.DoesNotContain("files", Saved().Conflicts);
    }

    // ── Changing keys ─────────────────────────────────────

    [Fact]
    public void ChangingKeysInSettings_ReleasesTheOldKeys_AndRegistersTheNewOnes()
    {
        _service.Register("files", "Ctrl+Alt+D", OnPressed);

        SaveUserKeys("files", "Ctrl+Alt+F");

        Assert.False(_registrar.Press("Ctrl+Alt+D"));
        Assert.True(_registrar.Press("Ctrl+Alt+F"));
    }

    [Fact]
    public void SavingAnotherModulesSettings_ReRegistersNothing()
    {
        _service.Register("files", "Ctrl+Alt+D", OnPressed);
        int attemptsBefore = _registrar.Attempts;

        _settings.Save("timer", new ShortcutSettings());

        Assert.Equal(attemptsBefore, _registrar.Attempts);
    }

    // ── Releasing ─────────────────────────────────────────

    [Fact]
    public void DisposingTheRegistration_ReleasesTheKeys()
    {
        var registration = _service.Register("files", "Ctrl+Alt+D", OnPressed);

        registration.Dispose();

        Assert.Empty(_registrar.Registered);
    }

    [Fact]
    public void DisposingTheService_ReleasesEveryShortcut()
    {
        _service.Register("files", "Ctrl+Alt+D", OnPressed);
        _service.Register("menu", "Ctrl+Alt+Space", OnPressed);

        _service.Dispose();

        Assert.Empty(_registrar.Registered);
    }

    [Fact]
    public void AllSevenDefaults_CanBeRegisteredTogether()
    {
        foreach (var (name, keys) in DefaultShortcuts.ByName)
        {
            _service.Register(name, keys, OnPressed);
        }

        Assert.Equal(7, _registrar.Registered.Count);
        Assert.DoesNotContain(_bus.Events, e => e.Type == CoveEventTypes.ShortcutConflict);
    }

    // ── Helpers ───────────────────────────────────────────

    private void OnPressed() => _pressed++;

    private ShortcutSettings Saved() => _settings.Get<ShortcutSettings>(ShortcutSettings.SectionId);

    private void SaveUserKeys(string name, string keys)
    {
        var settings = Saved();
        settings.Keys[name] = keys;
        _settings.Save(ShortcutSettings.SectionId, settings);
    }
}
