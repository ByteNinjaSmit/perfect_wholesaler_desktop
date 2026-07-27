using System.Text.Json;
using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>One selectable field in the export field picker (server-computed, per role).</summary>
public class ExportFieldOption
{
    [JsonPropertyName("key")]
    public string Key { get; set; } = string.Empty;

    [JsonPropertyName("label")]
    public string Label { get; set; } = string.Empty;
}

/// <summary>
/// Raw payload from POST /export/{module} — plain JSON columns + rows. The
/// server never formats a file; the desktop client turns this into CSV/XLSX
/// itself (see ExportService.BuildCsv/BuildXlsx).
/// </summary>
public class ExportDataResult
{
    [JsonPropertyName("columns")]
    public List<ExportFieldOption> Columns { get; set; } = new();

    [JsonPropertyName("rows")]
    public List<Dictionary<string, JsonElement>> Rows { get; set; } = new();
}

/// <summary>Desktop-internal result of an export request — the built file, ready to save.</summary>
public class ExportResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public byte[]? Bytes { get; set; }
    public string FileName { get; set; } = string.Empty;
}
