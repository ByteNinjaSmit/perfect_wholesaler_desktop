using System.Windows.Input;
using POS.Client.Models.Help;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services.Help;

/// <summary>
/// Single registry of shortcut gestures, resolved from the Help JSON by id
/// (<see cref="Constants.ShortcutIds"/>). New shortcuts use it so each key is
/// documented and bound in one place; existing handlers are left as they are.
/// </summary>
public sealed class ShortcutRegistry
{
    private readonly IHelpContentService _content;

    public ShortcutRegistry(IHelpContentService content) => _content = content;

    /// <summary>Parses an entry's Key / Modifiers names; false when either is not a valid WPF name.</summary>
    public static bool TryParseGesture(ShortcutEntry entry, out Key key, out ModifierKeys modifiers)
    {
        modifiers = ModifierKeys.None;
        var keyOk = Enum.TryParse(entry.Key, ignoreCase: true, out key) && Enum.IsDefined(key);
        var modOk = string.IsNullOrWhiteSpace(entry.Modifiers)
                    || Enum.TryParse(entry.Modifiers, ignoreCase: true, out modifiers);
        return keyOk && modOk;
    }

    /// <summary>True when the key press is the gesture registered under <paramref name="id"/>.</summary>
    public bool Matches(string id, KeyEventArgs e) => Matches(id, ResolveKey(e), e.KeyboardDevice.Modifiers);

    /// <summary>Pure overload used by <see cref="Matches(string, KeyEventArgs)"/> and tests.</summary>
    public bool Matches(string id, Key key, ModifierKeys modifiers) =>
        _content.FindShortcut(id) is { } entry
        && TryParseGesture(entry, out var expectedKey, out var expectedModifiers)
        && key == expectedKey
        && modifiers == expectedModifiers;

    /// <summary>Text to show for the shortcut (e.g. "Ctrl+Shift+E"); empty when the id is unknown.</summary>
    public string Display(string id) => _content.FindShortcut(id)?.Display ?? string.Empty;

    /// <summary>Alt combinations arrive as Key.System (real key in SystemKey); IME input as Key.ImeProcessed.</summary>
    private static Key ResolveKey(KeyEventArgs e) => e.Key switch
    {
        Key.System => e.SystemKey,
        Key.ImeProcessed => e.ImeProcessedKey,
        _ => e.Key,
    };
}
