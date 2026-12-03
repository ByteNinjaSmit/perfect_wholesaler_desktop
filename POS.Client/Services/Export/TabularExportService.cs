using System.IO;
using System.Windows;
using Microsoft.Win32;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;
using POS.Client.Views.Common;

namespace POS.Client.Services.Export;

/// <summary>
/// One export engine for every list / report: pages through the screen's own list API (so the
/// server applies the same filters and store scope as on screen), builds an .xlsx, PDF or CSV, asks
/// where to save it and offers to open it. Cancel or a failed page writes no file.
/// </summary>
public sealed class TabularExportService : ITabularExportService
{
    private const string DialogTitle = "Export";
    private const string DefaultBusinessName = "Perfect Wholesaler";
    private const string ExcelFilter = "Excel workbook (*.xlsx)|*.xlsx";
    private const string PdfFilter = "PDF document (*.pdf)|*.pdf";
    private const string CsvFilter = "CSV file (*.csv)|*.csv";
    private const string ExcelExtension = "xlsx";
    private const string PdfExtension = "pdf";
    private const string CsvExtension = "csv";

    private readonly IAuthService _auth;

    public TabularExportService(IAuthService auth) => _auth = auth;

    public async Task<ExportOutcome> ExportAsync(IExportableList source, ExportFileType type,
        IProgress<ExportProgress>? progress = null, CancellationToken ct = default)
    {
        if (!source.CanExport)
        {
            DialogService.Warning("You don't have permission to export this list.", "Access Denied");
            return new ExportOutcome(ExportStatus.Failed, Message: "No export permission.");
        }

        var owner = ActiveWindow();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        ExportProgressWindow? window = null;
        try
        {
            source.BeginExport();
            var columns = source.ExportColumns;
            var filters = source.ExportFilterSummary().ToList();
            var cap = type == ExportFileType.Pdf ? ExportLimits.MaxRowsPdf : ExportLimits.MaxRowsExcel;

            var reporter = new Progress<ExportProgress>(p => { progress?.Report(p); window?.Report(p); });
            var loaded = await ExportPageLoop.LoadAllAsync(
                async (page, token) =>
                {
                    var result = await source.FetchExportPageAsync(page, ExportLimits.FetchPageSize, token);
                    if (page == 1 && progress == null && result.TotalCount > ExportLimits.FetchPageSize && window == null)
                        window = ExportProgressWindow.ShowProgress(owner, cts, DialogTitle);
                    return result;
                },
                cap, (total, max) => ConfirmOverCap(type, total, max), reporter, cts.Token);
            window?.Finish();
            window = null;

            if (loaded.Truncated) filters.Add(("Rows", $"first {loaded.Rows.Count:N0} of {loaded.TotalCount:N0}"));
            var sections = source.ExportSections();
            var sheet = new ExportSheet(source.ExportTitle, columns, loaded.Rows, sections.Count > 0 ? sections : null);
            var doc = new ExportDocument(source.ExportTitle, source.ExportFileSlug, filters, new[] { sheet });
            var header = BuildHeader();

            var path = PickPath(type, source, header.GeneratedAt);
            if (path == null) return new ExportOutcome(ExportStatus.Cancelled);

            Write(type, doc, header, path);
            ExportPreferences.SetLastFolder(Path.GetDirectoryName(path));
            var note = loaded.Truncated ? $"Limited to the first {loaded.Rows.Count:N0} of {loaded.TotalCount:N0} rows." : null;
            ExportProgressWindow.ShowResult(owner, path, loaded.Rows.Count, note);
            return new ExportOutcome(ExportStatus.Saved, path, loaded.Rows.Count);
        }
        catch (OperationCanceledException)
        {
            return new ExportOutcome(ExportStatus.Cancelled);
        }
        catch (IOException ex)
        {
            return Fail($"Could not write the file. Close it if it is open in Excel or another program, then retry.\n\n{ex.Message}");
        }
        catch (Exception ex)
        {
            return Fail(ex.Message);
        }
        finally
        {
            window?.Finish();
        }
    }

    private static ExportOutcome Fail(string message)
    {
        DialogService.Error(message, DialogTitle);
        return new ExportOutcome(ExportStatus.Failed, Message: message);
    }

    private static bool ConfirmOverCap(ExportFileType type, int total, int max) =>
        DialogService.Confirm(
            type == ExportFileType.Pdf
                ? $"{total:N0} rows match, but a PDF holds at most {max:N0}.\n\nExport the first {max:N0} rows to PDF? (Choose No and use Excel to export every row.)"
                : $"{total:N0} rows match, but {(type == ExportFileType.Csv ? "a CSV" : "an Excel")} export holds at most {max:N0}.\n\nExport the first {max:N0} rows?",
            DialogTitle);

    /// <summary>Save-dialog title, filter and extension per file type.</summary>
    private static (string Title, string Filter, string Extension) FileTypeInfo(ExportFileType type) => type switch
    {
        ExportFileType.Excel => ("Save Excel export", ExcelFilter, ExcelExtension),
        ExportFileType.Csv => ("Save CSV export", CsvFilter, CsvExtension),
        _ => ("Save PDF export", PdfFilter, PdfExtension),
    };

    private ExportHeader BuildHeader()
    {
        var user = _auth.CurrentUser;
        var business = string.IsNullOrWhiteSpace(PrintBranding.BusinessName) ? DefaultBusinessName : PrintBranding.BusinessName;
        var by = string.IsNullOrWhiteSpace(user?.FullName) ? user?.Username : user.FullName;
        return new ExportHeader(business, PrintBranding.BusinessGstin, by ?? string.Empty, ExportFormatting.NowIst());
    }

    private static string? PickPath(ExportFileType type, IExportableList source, DateTime generatedAt)
    {
        var info = FileTypeInfo(type);
        var period = source.ExportPeriod;
        var dialog = new SaveFileDialog
        {
            Title = info.Title,
            Filter = info.Filter,
            DefaultExt = info.Extension,
            AddExtension = true,
            OverwritePrompt = true,
            InitialDirectory = ExportPreferences.ResolveFolder(),
            FileName = ExportFileName.Build(source.ExportFileSlug, source.ExportScope, period?.From, period?.To,
                generatedAt, info.Extension),
        };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    private static void Write(ExportFileType type, ExportDocument doc, ExportHeader header, string path)
    {
        if (type == ExportFileType.Excel)
        {
            XlsxTableWriter.Save(doc, header, path);
            return;
        }
        if (type == ExportFileType.Csv)
        {
            CsvTableWriter.Save(doc, path);
            return;
        }

        var job = new PrintJob
        {
            Title = doc.Title,
            FileStem = doc.FileSlug,
            Paper = PrintPaper.A4,
            Paginator = new PdfTablePaginator(doc, header),
        };
        PrintOutput.SavePdfTo(job, path);
    }

    private static Window? ActiveWindow() =>
        Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive) ?? Application.Current?.MainWindow;
}
