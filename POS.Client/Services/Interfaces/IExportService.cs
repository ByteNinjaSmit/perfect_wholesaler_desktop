using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// Generic data-export client — talks to the server's /export/:module registry
/// (src/modules/export). One implementation serves every exportable module;
/// the module key + field list are just request parameters.
/// </summary>
public interface IExportService
{
    /// <summary>Field catalog for the picker UI — already filtered to the caller's role by the server.</summary>
    Task<List<ExportFieldOption>> GetFieldsAsync(string module);

    /// <summary>Streams the export file (CSV/XLSX) for the given field selection + filters.</summary>
    Task<ExportResult> ExportAsync(
        string module,
        List<string> fields,
        Dictionary<string, string?> filters,
        string format,
        string? financialYearId);
}
