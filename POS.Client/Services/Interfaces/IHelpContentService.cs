using POS.Client.Models.Help;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// Loads the embedded Help content (Resources/Help/help-content.json) once and
/// answers section, shortcut, topic and search queries over it.
/// </summary>
public interface IHelpContentService
{
    /// <summary>The parsed content; empty when the file is missing or corrupt (see <see cref="LoadError"/>).</summary>
    HelpContent Content { get; }

    /// <summary>Why the content could not be loaded, or null when it loaded fine.</summary>
    string? LoadError { get; }

    /// <summary>Sections in display order that the user may see (super admin sees all).</summary>
    IReadOnlyList<HelpSection> GetSections(IPermissionService permissions);

    /// <summary>Shortcuts of one section, in file order.</summary>
    IReadOnlyList<ShortcutEntry> GetShortcuts(string sectionId);

    /// <summary>How-to topics of one section, in file order.</summary>
    IReadOnlyList<HelpTopic> GetTopics(string sectionId);

    /// <summary>The shortcut with this id, or null.</summary>
    ShortcutEntry? FindShortcut(string shortcutId);

    /// <summary>Section that documents the screen with this navigation key, or null.</summary>
    HelpSection? SectionForScreen(string? navKey);

    /// <summary>
    /// Case-insensitive, every-word match over titles, actions, keys, notes, keywords and steps.
    /// Sections hidden from <paramref name="permissions"/> (when given) are left out.
    /// </summary>
    HelpSearchResult Search(string? text, IPermissionService? permissions = null);
}
