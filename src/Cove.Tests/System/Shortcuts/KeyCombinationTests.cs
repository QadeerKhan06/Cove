using System.Windows.Input;
using Cove.SystemModules.Shortcuts;

namespace Cove.Tests.SystemModules.Shortcuts;

public sealed class KeyCombinationTests
{
    [Theory]
    [InlineData("Ctrl+Alt+D", ModifierKeys.Control | ModifierKeys.Alt, Key.D)]
    [InlineData("Ctrl+Alt+Space", ModifierKeys.Control | ModifierKeys.Alt, Key.Space)]
    [InlineData("ctrl + alt + space", ModifierKeys.Control | ModifierKeys.Alt, Key.Space)]
    [InlineData("Control+Shift+F5", ModifierKeys.Control | ModifierKeys.Shift, Key.F5)]
    [InlineData("Win+Alt+1", ModifierKeys.Windows | ModifierKeys.Alt, Key.D1)]
    [InlineData("Alt+Ctrl+D", ModifierKeys.Control | ModifierKeys.Alt, Key.D)]
    public void TryParse_ReadsValidCombinations(string text, ModifierKeys modifiers, Key key)
    {
        Assert.True(KeyCombination.TryParse(text, out var combination));
        Assert.Equal(new KeyCombination(modifiers, key), combination);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("D")]                 // no modifier
    [InlineData("Shift+D")]           // Shift alone would take over typing
    [InlineData("Ctrl+Alt")]          // no main key
    [InlineData("Ctrl+Alt+D+E")]      // two main keys
    [InlineData("Ctrl+Alt+Banana")]   // unknown key
    [InlineData("Ctrl++D")]           // empty part
    [InlineData("Ctrl+Alt+LeftShift")] // a modifier as the main key
    [InlineData("Ctrl+Alt+44")]       // a raw number, not a key name
    public void TryParse_RejectsUnusableText(string? text)
    {
        Assert.False(KeyCombination.TryParse(text, out var combination));
        Assert.Null(combination);
    }

    [Theory]
    [InlineData("alt+ctrl+d", "Ctrl+Alt+D")]
    [InlineData("Ctrl+Alt+Space", "Ctrl+Alt+Space")]
    [InlineData("win+ctrl+shift+alt+f12", "Ctrl+Alt+Shift+Win+F12")]
    [InlineData("Ctrl+Alt+7", "Ctrl+Alt+7")]
    public void ToString_WritesTheStandardForm(string text, string expected)
    {
        Assert.Equal(expected, KeyCombination.Parse(text).ToString());
    }

    [Fact]
    public void Parse_ThrowsAPlainMessageForBadText()
    {
        var error = Assert.Throws<FormatException>(() => KeyCombination.Parse("Shift+D"));

        Assert.Contains("Ctrl+Alt+D", error.Message);
    }

    [Fact]
    public void EveryDefaultShortcutIsValid()
    {
        Assert.All(DefaultShortcuts.ByName.Values, keys => Assert.True(KeyCombination.TryParse(keys, out _), keys));
    }
}
