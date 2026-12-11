using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.Json;
using POS.Client.Constants;
using POS.Client.Models.Help;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services.Help;

/// <summary>Lazy-loading, caching reader of the embedded Help JSON.</summary>
public sealed class HelpContentService : IHelpContentService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly Lazy<Loaded> _loaded;

    public HelpContentService() : this(ReadEmbeddedJson) { }

    private HelpContentService(Func<string> readJson) => _loaded = new Lazy<Loaded>(() => Load(readJson));

    /// <summary>Builds a service over a JSON string (tests, previews).</summary>
    public static HelpContentService FromJson(string json) => new(() => json);

    public HelpContent Content => _loaded.Value.Content;
    public string? LoadError => _loaded.Value.Error;

    public IReadOnlyList<HelpSection> GetSections(IPermissionService permissions) =>
        Content.Sections.Where(s => IsVisible(s, permissions)).ToList();

    public IReadOnlyList<ShortcutEntry> GetShortcuts(string sectionId) =>
        _loaded.Value.ShortcutsBySection.GetValueOrDefault(sectionId) ?? (IReadOnlyList<ShortcutEntry>)Array.Empty<ShortcutEntry>();

    public IReadOnlyList<HelpTopic> GetTopics(string sectionId) =>
        _loaded.Value.TopicsBySection.GetValueOrDefault(sectionId) ?? (IReadOnlyList<HelpTopic>)Array.Empty<HelpTopic>();

    public ShortcutEntry? FindShortcut(string shortcutId) =>
        _loaded.Value.ShortcutsById.GetValueOrDefault(shortcutId);

    public HelpSection? SectionForScreen(string? navKey) =>
        string.IsNullOrWhiteSpace(navKey) ? null : _loaded.Value.SectionByScreen.GetValueOrDefault(navKey);

    public HelpSearchResult Search(string? text, IPermissionService? permissions = null)
    {
        var tokens = (text ?? string.Empty)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Length == 0) return HelpSearchResult.None;

        var loaded = _loaded.Value;
        bool Allowed(string sectionId) =>
            loaded.SectionById.TryGetValue(sectionId, out var s) && (permissions is null || IsVisible(s, permissions));
        string TitleOf(string sectionId) => loaded.SectionById.GetValueOrDefault(sectionId)?.Title ?? string.Empty;
        bool Matches(string haystack) =>
            tokens.All(t => haystack.Contains(t, StringComparison.OrdinalIgnoreCase));

        var shortcuts = Content.Shortcuts
            .Where(s => Allowed(s.Section)
                && Matches($"{TitleOf(s.Section)} {s.Action} {s.Display} {s.Key} {s.Modifiers} {s.Notes}"))
            .ToList();
        var topics = Content.Topics
            .Where(t => Allowed(t.Section)
                && Matches($"{TitleOf(t.Section)} {t.Title} {string.Join(' ', t.Keywords)} {string.Join(' ', t.Steps)}"))
            .ToList();
        return new HelpSearchResult(shortcuts, topics);
    }

    /// <summary>Section visibility by RBAC: super admin sees all; otherwise any listed module grants it.</summary>
    private static bool IsVisible(HelpSection section, IPermissionService permissions)
    {
        if (permissions.IsSuperAdmin) return true;
        // A section that only documents supplier screens is head-office only.
        if (!permissions.CanSeeSuppliers && section.Screens.Count > 0 && section.Screens.All(SupplierScreens.Contains))
            return false;
        if (string.IsNullOrWhiteSpace(section.Module)) return true;
        return section.Module
            .Split(HelpContentKeys.ModuleSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(m => m != AppRoles.SuperAdmin && permissions.HasModule(m));
    }

    private static string ReadEmbeddedJson()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var name = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith(HelpContentKeys.ResourceFileName, StringComparison.OrdinalIgnoreCase))
            ?? throw new FileNotFoundException($"Embedded resource '{HelpContentKeys.ResourceFileName}' not found.");
        using var stream = assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static Loaded Load(Func<string> readJson)
    {
        try
        {
            var content = JsonSerializer.Deserialize<HelpContent>(readJson(), JsonOptions)
                          ?? throw new JsonException("Help content is empty.");
            return Loaded.From(content, null);
        }
        catch (Exception ex)
        {
            Trace.TraceError($"Help content could not be loaded: {ex}");
            return Loaded.From(HelpContent.Empty, ex.Message);
        }
    }

    /// <summary>Content plus the lookup tables built once from it.</summary>
    private sealed class Loaded
    {
        public required HelpContent Content { get; init; }
        public string? Error { get; init; }
        public required Dictionary<string, HelpSection> SectionById { get; init; }
        public required Dictionary<string, HelpSection> SectionByScreen { get; init; }
        public required Dictionary<string, ShortcutEntry> ShortcutsById { get; init; }
        public required Dictionary<string, IReadOnlyList<ShortcutEntry>> ShortcutsBySection { get; init; }
        public required Dictionary<string, IReadOnlyList<HelpTopic>> TopicsBySection { get; init; }

        public static Loaded From(HelpContent raw, string? error)
        {
            var content = raw with { Sections = raw.Sections.OrderBy(s => s.Order).ToList() };
            var screens = new Dictionary<string, HelpSection>(StringComparer.OrdinalIgnoreCase);
            foreach (var section in content.Sections)
                foreach (var screen in section.Screens.Where(s => s != HelpContentKeys.GlobalScreen))
                    screens.TryAdd(screen, section);

            return new Loaded
            {
                Content = content,
                Error = error,
                SectionById = content.Sections.GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.First()),
                SectionByScreen = screens,
                ShortcutsById = content.Shortcuts.GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.First()),
                ShortcutsBySection = content.Shortcuts.GroupBy(s => s.Section)
                    .ToDictionary(g => g.Key, g => (IReadOnlyList<ShortcutEntry>)g.ToList()),
                TopicsBySection = content.Topics.GroupBy(t => t.Section)
                    .ToDictionary(g => g.Key, g => (IReadOnlyList<HelpTopic>)g.ToList()),
            };
        }
    }
}
