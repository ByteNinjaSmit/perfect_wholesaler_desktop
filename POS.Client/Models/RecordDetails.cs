namespace POS.Client.Models;

/// <summary>Read-only content of the settings details window (a store, a user or a role).</summary>
public sealed record RecordDetails(string Title, string Subtitle, IReadOnlyList<DetailSection> Sections)
{
    public string ImageCaption { get; init; } = string.Empty;
    public string ImageUrl { get; init; } = string.Empty;
    public bool HasImage => !string.IsNullOrWhiteSpace(ImageUrl);

    /// <summary>Module table of a role; empty for every other record.</summary>
    public IReadOnlyList<DetailPermission> Permissions { get; init; } = Array.Empty<DetailPermission>();
    public bool HasPermissions => Permissions.Count > 0;
}

/// <summary>A titled block of label + value lines.</summary>
public sealed record DetailSection(string Title, IReadOnlyList<DetailLine> Lines);

public sealed record DetailLine(string Label, string Value);

/// <summary>One module row of a role's permission table.</summary>
public sealed record DetailPermission(string Module, bool Create, bool Read, bool Update, bool Delete, bool Export)
{
    private const string Tick = "✓";

    public bool HasAccess => Create || Read || Update || Delete || Export;
    public string CreateMark => Mark(Create);
    public string ReadMark => Mark(Read);
    public string UpdateMark => Mark(Update);
    public string DeleteMark => Mark(Delete);
    public string ExportMark => Mark(Export);

    private static string Mark(bool granted) => granted ? Tick : string.Empty;
}
