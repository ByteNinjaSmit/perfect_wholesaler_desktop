using POS.Client.Services.Export;
using POS.Client.ViewModels.Export;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// Paged Excel / PDF export engine for list and report screens. Runs the whole interactive flow:
/// fetch every matching row (progress + cancel), build the file, Save dialog, then an
/// "Open file / Open folder" prompt.
/// </summary>
public interface ITabularExportService
{
    /// <param name="progress">When null the service shows its own progress window (multi-page exports only).</param>
    Task<ExportOutcome> ExportAsync(IExportableList source, ExportFileType type,
        IProgress<ExportProgress>? progress = null, CancellationToken ct = default);
}
