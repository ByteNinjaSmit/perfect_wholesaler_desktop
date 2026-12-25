using System.IO;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services.Import;

/// <summary>
/// Stock reduction import on the shared workbook plumbing: existing products only (barcode, then exact
/// name). No UI types.
/// </summary>
public sealed class StockReductionExcelImportService : IStockReductionExcelImportService
{
    private static readonly ImportSheet Sheet = new(
        StockReductionImportColumns.TemplateSheetName,
        StockReductionImportColumns.All,
        StockReductionConstants.MaxLines,
        new[]
        {
            $"Rows are added to the stock reduction screen for review; nothing is removed until you press Save. Max {StockReductionConstants.MaxLines} rows.",
            "Only existing products are matched. Unknown products are reported and skipped. Delete the example row before importing.",
        });

    private readonly IProductService _productService;

    public StockReductionExcelImportService(IProductService productService) => _productService = productService;

    public async Task<StockReductionImportResult> ReadAsync(string path, CancellationToken ct = default)
    {
        var result = new StockReductionImportResult();
        var rows = ImportWorkbook.ReadFile(path, stream => Parse(stream, result));

        var resolver = new ImportProductResolver(_productService);
        foreach (var row in rows)
        {
            ct.ThrowIfCancellationRequested();
            var (product, problem) = await resolver.ResolveAsync(row.Barcode, row.ProductName);
            if (product == null) result.Issues.Add(new ImportIssue(row.RowNumber, problem!));
            else result.Lines.Add(new StockReductionImportLine(row, product));
        }

        result.Issues.Sort((a, b) => a.RowNumber.CompareTo(b.RowNumber));
        return result;
    }

    public IReadOnlyList<StockReductionImportRow> Parse(Stream workbook, StockReductionImportResult result)
        => ImportWorkbook.Parse<StockReductionImportRow>(workbook, Sheet, result, TryBuildRow);

    public void WriteTemplate(string path) => ImportWorkbook.WriteTemplate(path, Sheet);

    private static bool TryBuildRow(ImportRowReader cells, out StockReductionImportRow? row, out string? error)
    {
        row = null;
        var problems = new List<string>();

        var barcode = cells.Text(StockReductionImportColumns.Barcode);
        var name    = cells.Text(StockReductionImportColumns.ProductName);
        if (string.IsNullOrWhiteSpace(barcode) && string.IsNullOrWhiteSpace(name))
            problems.Add("product identifier (Barcode or ProductName) is empty");

        var qty = cells.Number(StockReductionImportColumns.Quantity, problems, required: true);
        if (qty is <= 0) problems.Add("Quantity must be greater than 0");

        if (problems.Count > 0)
        {
            error = string.Join("; ", problems) + ".";
            return false;
        }

        error = null;
        row = new StockReductionImportRow
        {
            RowNumber   = cells.RowNumber,
            Barcode     = barcode,
            ProductName = name,
            Quantity    = qty!.Value,
        };
        return true;
    }
}
