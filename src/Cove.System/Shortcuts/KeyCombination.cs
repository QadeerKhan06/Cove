using System.Diagnostics.CodeAnalysis;
using System.Windows.Input;

namespace Cove.SystemModules.Shortcuts;

/// <summary>
/// A shortcut's keys, e.g. Ctrl+Alt+D: some modifier keys plus one main key.
/// Converts between the text form used in settings and the contract ("Ctrl+Alt+D") and the
/// WPF key values needed to register it with Windows.
/// </summary>
/// <param name="Modifiers">Ctrl, Alt, Shift and/or Win. Always includes Ctrl, Alt or Win.</param>
/// <param name="Key">The main key, e.g. <see cref="Key.D"/> or <see cref="Key.Space"/>. Never a modifier key.</param>
/// <example>
/// <code>
/// if (KeyCombination.TryParse("Ctrl+Alt+D", out var keys))
/// {
///     Console.WriteLine(keys);   // "Ctrl+Alt+D"
/// }
/// </code>
/// </example>
public sealed record KeyCombination(ModifierKeys Modifiers, Key Key)
{
    // Ctrl, Alt or Win must be part of a global shortcut. Shift alone isn't enough: Shift+D would
    // take over typing a capital D in every app.
    private const ModifierKeys RequiredModifiers = ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows;

    private static readonly Key[] ModifierKeysAsMainKey =
    [
        Key.LeftCtrl, Key.RightCtrl, Key.LeftAlt, Key.RightAlt,
        Key.LeftShift, Key.RightShift, Key.LWin, Key.RWin, Key.System,
    ];

    /// <summary>
    /// Reads text such as "Ctrl+Alt+D" or "ctrl + alt + space". Returns false for anything that
    /// isn't a usable global shortcut: no Ctrl/Alt/Win, no main key, an unknown key, or two main keys.
    /// </summary>
    public static bool TryParse(string? text, [NotNullWhen(true)] out KeyCombination? combination)
    {
        combination = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        ModifierKeys modifiers = ModifierKeys.None;
        Key? mainKey = null;

        foreach (string rawPart in text.Split('+'))
        {
            string part = rawPart.Trim();
            ModifierKeys? modifier = ParseModifier(part);
            if (modifier is not null)
            {
                modifiers |= modifier.Value;
            }
            else if (mainKey is null && TryParseKey(part, out Key key))
            {
                mainKey = key;
            }
            else
            {
                // An unknown word, an empty part ("Ctrl++D"), or a second main key.
                return false;
            }
        }

        if (mainKey is null || (modifiers & RequiredModifiers) == ModifierKeys.None)
        {
            return false;
        }

        combination = new KeyCombination(modifiers, mainKey.Value);
        return true;
    }

    /// <summary>Like <see cref="TryParse"/>, but throws if <paramref name="text"/> isn't a valid combination.</summary>
    /// <exception cref="FormatException"><paramref name="text"/> isn't a valid global shortcut.</exception>
    public static KeyCombination Parse(string text) =>
        TryParse(text, out var combination)
            ? combination
            : throw new FormatException($"\"{text}\" isn't a valid shortcut. Use something like \"Ctrl+Alt+D\".");

    /// <summary>The text form, always in the same order: Ctrl, Alt, Shift, Win, then the key. E.g. "Ctrl+Alt+D".</summary>
    public override string ToString()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(ModifierKeys.Control))
        {
            parts.Add("Ctrl");
        }

        if (Modifiers.HasFlag(ModifierKeys.Alt))
        {
            parts.Add("Alt");
        }

        if (Modifiers.HasFlag(ModifierKeys.Shift))
        {
            parts.Add("Shift");
        }

        if (Modifiers.HasFlag(ModifierKeys.Windows))
        {
            parts.Add("Win");
        }

        parts.Add(KeyName(Key));
        return string.Join("+", parts);
    }

    private static ModifierKeys? ParseModifier(string part) => part.ToLowerInvariant() switch
    {
        "ctrl" or "control" => ModifierKeys.Control,
        "alt" => ModifierKeys.Alt,
        "shift" => ModifierKeys.Shift,
        "win" or "windows" => ModifierKeys.Windows,
        _ => null,
    };

    private static bool TryParseKey(string part, out Key key)
    {
        key = Key.None;
        if (part.Length == 0)
        {
            return false;
        }

        // "1" means the number key above the letters, which WPF calls D1.
        if (part.Length == 1 && char.IsAsciiDigit(part[0]))
        {
            key = Key.D0 + (part[0] - '0');
            return true;
        }

        // Only names (not numbers): Enum.TryParse would otherwise accept "44" as a raw key value.
        if (!char.IsAsciiLetter(part[0])
            || !Enum.TryParse(part, ignoreCase: true, out key)
            || !Enum.IsDefined(key)
            || key == Key.None
            || ModifierKeysAsMainKey.Contains(key))
        {
            key = Key.None;
            return false;
        }

        return true;
    }

    private static string KeyName(Key key) =>
        key is >= Key.D0 and <= Key.D9 ? ((int)(key - Key.D0)).ToString() : key.ToString();
}
