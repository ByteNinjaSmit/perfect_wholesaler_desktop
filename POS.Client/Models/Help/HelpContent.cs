namespace POS.Client.Models.Help;

/// <summary>A Help section (one per screen group). Shortcuts and topics reference it by <see cref="Id"/>.</summary>
public sealed record HelpSection
{
    public string Id { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    /// <summary>Navigation keys the section covers; "*" = global; empty = not tied to a screen.</summary>
    public IReadOnlyList<string> Screens { get; init; } = Array.Empty<string>();
    /// <summary>RBAC module key(s), '|' separated (any one grants access); null = everyone; "super_admin" = super admin only.</summary>
    public string? Module { get; init; }
    public int Order { get; init; }
}

/// <summary>One documented key gesture. <see cref="Key"/>/<see cref="Modifiers"/> are WPF enum names.</summary>
public sealed record ShortcutEntry
{
    public string Id { get; init; } = string.Empty;
    public string Section { get; init; } = string.Empty;
    public string Key { get; init; } = string.Empty;
    public string Modifiers { get; init; } = string.Empty;
    public string Display { get; init; } = string.Empty;
    public string Action { get; init; } = string.Empty;
    public string Notes { get; init; } = string.Empty;
    /// <summary>Ids of shortcuts this entry intentionally shadows on its screens.</summary>
    public IReadOnlyList<string> Overrides { get; init; } = Array.Empty<string>();
}

/// <summary>A short how-to guide made of ordered steps.</summary>
public sealed record HelpTopic
{
    public string Id { get; init; } = string.Empty;
    public string Section { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public IReadOnlyList<string> Steps { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Keywords { get; init; } = Array.Empty<string>();
}

/// <summary>Root of Resources/Help/help-content.json.</summary>
public sealed record HelpContent
{
    public int Version { get; init; }
    public IReadOnlyList<HelpSection> Sections { get; init; } = Array.Empty<HelpSection>();
    public IReadOnlyList<ShortcutEntry> Shortcuts { get; init; } = Array.Empty<ShortcutEntry>();
    public IReadOnlyList<HelpTopic> Topics { get; init; } = Array.Empty<HelpTopic>();

    public static HelpContent Empty { get; } = new();
}

/// <summary>Shortcuts and topics matching a Help search.</summary>
public sealed record HelpSearchResult(IReadOnlyList<ShortcutEntry> Shortcuts, IReadOnlyList<HelpTopic> Topics)
{
    public static HelpSearchResult None { get; } = new(Array.Empty<ShortcutEntry>(), Array.Empty<HelpTopic>());
}
