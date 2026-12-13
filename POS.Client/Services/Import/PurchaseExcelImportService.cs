using System.IO;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services.Import;

/// <summary>
/// Bulk purchase import: parses an .xlsx (<see cref="ImportWorkbook"/>), validates each row, and resolves it
/// to an EXISTING product (<see cref="ImportProductResolver"/>). Never creates products. No UI types, so
/// the parsing/validation half is unit-testable via <see cref="Parse"/>.
/// </summary>
public sealed class PurchaseExcelImportService : IPurchaseExcelImportService
{
    private static readonly ImportSheet Sheet = new(
        PurchaseImportColumns.TemplateSheetName,
        PurchaseImportColumns.All,
        PurchaseImportColumns.MaxDataRows,
        new[]
        {
            $"Rows are added to the purchase grid for review; nothing is saved until you save the bill. Max {PurchaseImportColumns.MaxDataRows} rows.",
            "Only existing products are matched. Unknown products are reported and skipped, never created. Delete the example row before importing.",
        });

    private readonly IProductService _productService;

    public PurchaseExcelImportService(IProductService productService)
    {
        _productService = productService;
    }

    public async Task<PurchaseImportResult> ReadAsync(string path, CancellationToken ct = default)
    {
        var result = new PurchaseImportResult();
        var rows = ImportWorkbook.ReadFile(path, stream => Parse(stream, result));

        var resolver = new ImportProductResolver(_productService);
        foreach (var row in rows)
        {
            ct.ThrowIfCancellationRequested();
            var (product, problem) = await resolver.ResolveAsync(row.Barcode, row.ProductName);
            if (product == null) result.Issues.Add(new ImportIssue(row.RowNumber, problem!));
            else result.Lines.Add(new PurchaseImportLine(row, product));
        }

        result.Issues.Sort((a, b) => a.RowNumber.CompareTo(b.RowNumber));
        return result;
    }

    public IReadOnlyList<PurchaseImportRow> Parse(Stream workbook, PurchaseImportResult result)
        => ImportWorkbook.Parse<PurchaseImportRow>(workbook, Sheet, result, TryBuildRow);

    public void WriteTemplate(string path) => ImportWorkbook.WriteTemplate(path, Sheet);

    private static bool TryBuildRow(ImportRowReader cells, out PurchaseImportRow? row, out string? error)
    {
        row = null;
        var problems = new List<string>();

        var barcode = cells.Text(PurchaseImportColumns.Barcode);
        var name    = cells.Text(PurchaseImportColumns.ProductName);
        if (string.IsNullOrWhiteSpace(barcode) && string.IsNullOrWhiteSpace(name))
            problems.Add("product identifier (Barcode or ProductName) is empty");

        var qty  = cells.Number(PurchaseImportColumns.Quantity, problems, required: true);
        var rate = cells.Number(PurchaseImportColumns.PurchaseRate, problems, required: true);
        var free = cells.Number(PurchaseImportColumns.FreeQuantity, problems);
        var mrp  = cells.Number(PurchaseImportColumns.Mrp, problems);
        var gst  = cells.Number(PurchaseImportColumns.GstPercent, problems);
        var disc = cells.Number(PurchaseImportColumns.DiscountPercent, problems);
        var retail    = cells.Number(PurchaseImportColumns.RetailRate, problems);
        var wholesale = cells.Number(PurchaseImportColumns.WholesaleRate, problems);

        if (qty is <= 0) problems.Add("Quantity must be greater than 0");
        if (rate is < 0) problems.Add("PurchaseRate cannot be negative");
        if (free is < 0) problems.Add("FreeQuantity cannot be negative");
        if (mrp is < 0) problems.Add("MRP cannot be negative");
        if (retail is < 0) problems.Add("RetailRate cannot be negative");
        if (wholesale is < 0) problems.Add("WholesaleRate cannot be negative");
        if (gst is < 0 or > PurchaseImportColumns.MaxPercent) problems.Add("GstPercent must be between 0 and 100");
        if (disc is < 0 or > PurchaseImportColumns.MaxPercent) problems.Add("DiscountPercent must be between 0 and 100");

        if (problems.Count > 0)
        {
            error = string.Join("; ", problems) + ".";
            return false;
        }

        error = null;
        row = new PurchaseImportRow
        {
            RowNumber       = cells.RowNumber,
            Barcode         = string.IsNullOrWhiteSpace(barcode) ? null : barcode,
            ProductName     = string.IsNullOrWhiteSpace(name) ? null : name,
            Quantity        = qty!.Value,
            PurchaseRate    = rate!.Value,
            FreeQuantity    = free,
            Mrp             = mrp,
            GstPercent      = gst,
            DiscountPercent = disc,
            RetailRate      = retail,
            WholesaleRate   = wholesale,
        };
        return true;
    }
}
