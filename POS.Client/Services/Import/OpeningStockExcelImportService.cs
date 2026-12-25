using System.IO;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services.Import;

/// <summary>
/// Opening stock import on the shared workbook plumbing: existing products only (barcode, then exact
/// name). No UI types.
/// </summary>
public sealed class OpeningStockExcelImportService : IOpeningStockExcelImportService
{
    private static readonly ImportSheet Sheet = new(
        OpeningStockImportColumns.TemplateSheetName,
        OpeningStockImportColumns.All,
        OpeningStockConstants.MaxLines,
        new[]
        {
            $"Rows are added to the opening stock screen for review; nothing is saved until you press Save. Max {OpeningStockConstants.MaxLines} rows.",
            "Only existing products are matched. Unknown products are reported and skipped, never created. Delete the example row before importing.",
        });

    private readonly IProductService _productService;

    public OpeningStockExcelImportService(IProductService productService) => _productService = productService;

    public async Task<OpeningStockImportResult> ReadAsync(string path, CancellationToken ct = default)
    {
        var result = new OpeningStockImportResult();
        var rows = ImportWorkbook.ReadFile(path, stream => Parse(stream, result));

        var resolver = new ImportProductResolver(_productService);
        foreach (var row in rows)
        {
            ct.ThrowIfCancellationRequested();
            var (product, problem) = await resolver.ResolveAsync(row.Barcode, row.ProductName);
            if (product == null) result.Issues.Add(new ImportIssue(row.RowNumber, problem!));
            else result.Lines.Add(new OpeningStockImportLine(row, product));
        }

        result.Issues.Sort((a, b) => a.RowNumber.CompareTo(b.RowNumber));
        return result;
    }

    public IReadOnlyList<OpeningStockImportRow> Parse(Stream workbook, OpeningStockImportResult result)
        => ImportWorkbook.Parse<OpeningStockImportRow>(workbook, Sheet, result, TryBuildRow);

    public void WriteTemplate(string path) => ImportWorkbook.WriteTemplate(path, Sheet);

    private static bool TryBuildRow(ImportRowReader cells, out OpeningStockImportRow? row, out string? error)
    {
        row = null;
        var problems = new List<string>();

        var barcode = cells.Text(OpeningStockImportColumns.Barcode);
        var name    = cells.Text(OpeningStockImportColumns.ProductName);
        if (string.IsNullOrWhiteSpace(barcode) && string.IsNullOrWhiteSpace(name))
            problems.Add("product identifier (Barcode or ProductName) is empty");

        var qty       = cells.Number(OpeningStockImportColumns.Quantity, problems, required: true);
        var rate      = cells.Number(OpeningStockImportColumns.PurchaseRate, problems);
        var mrp       = cells.Number(OpeningStockImportColumns.Mrp, problems);
        var retail    = cells.Number(OpeningStockImportColumns.RetailRate, problems);
        var wholesale = cells.Number(OpeningStockImportColumns.WholesaleRate, problems);

        if (qty is <= 0) problems.Add("Quantity must be greater than 0");
        if (rate is <= 0) problems.Add("PurchaseRate must be greater than 0");
        if (mrp is <= 0) problems.Add("MRP must be greater than 0");
        if (retail is <= 0) problems.Add("RetailRate must be greater than 0");
        if (wholesale is <= 0) problems.Add("WholesaleRate must be greater than 0");

        if (problems.Count > 0)
        {
            error = string.Join("; ", problems) + ".";
            return false;
        }

        error = null;
        row = new OpeningStockImportRow
        {
            RowNumber     = cells.RowNumber,
            Barcode       = barcode,
            ProductName   = name,
            Quantity      = qty!.Value,
            PurchaseRate  = rate,
            Mrp           = mrp,
            RetailRate    = retail,
            WholesaleRate = wholesale,
        };
        return true;
    }
}
