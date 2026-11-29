using System.Globalization;
using System.IO;
using System.Text;
using ClosedXML.Excel;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services.Import;

/// <summary>
/// Bulk purchase import: parses an .xlsx (ClosedXML), validates each row, and resolves it to an
/// EXISTING product (barcode first, then exact product name). Never creates products. No UI types, so
/// the parsing/validation half is unit-testable via <see cref="Parse"/>.
/// </summary>
public sealed class PurchaseExcelImportService : IPurchaseExcelImportService
{
    private const string HeaderFillColor = "#E8ECF1";
    private const string RequiredFillColor = "#FFF3CD";
    private const int HeaderRow = 1;
    private const int ExampleRow = 2;

    private readonly IProductService _productService;

    public PurchaseExcelImportService(IProductService productService)
    {
        _productService = productService;
    }

    // ═══════════════════════════════════════════════════════════════
    // READ
    // ═══════════════════════════════════════════════════════════════

    public async Task<PurchaseImportResult> ReadAsync(string path, CancellationToken ct = default)
    {
        var result = new PurchaseImportResult();
        IReadOnlyList<PurchaseImportRow> rows;
        try
        {
            // FileShare.ReadWrite: the user may still have the workbook open in Excel.
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            rows = Parse(stream, result);
        }
        catch (IOException ex)
        {
            throw new InvalidDataException($"Could not read the file: {ex.Message}", ex);
        }

        var cache = new Dictionary<string, Product?>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var (product, problem) = await ResolveProductAsync(row, cache);
                if (product == null) result.Issues.Add(new PurchaseImportIssue(row.RowNumber, problem!));
                else result.Lines.Add(new PurchaseImportLine(row, product));
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                result.Issues.Add(new PurchaseImportIssue(row.RowNumber, $"Product lookup failed ({ex.Message})."));
            }
        }

        result.Issues.Sort((a, b) => a.RowNumber.CompareTo(b.RowNumber));
        return result;
    }

    public IReadOnlyList<PurchaseImportRow> Parse(Stream workbook, PurchaseImportResult result)
    {
        XLWorkbook wb;
        try { wb = new XLWorkbook(workbook); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new InvalidDataException("This is not a valid .xlsx workbook.", ex);
        }

        using (wb)
        {
            var ws = wb.Worksheets.FirstOrDefault(w => w.Name.Equals(PurchaseImportColumns.TemplateSheetName, StringComparison.OrdinalIgnoreCase))
                     ?? wb.Worksheets.FirstOrDefault()
                     ?? throw new InvalidDataException("The workbook has no sheets.");

            var lastRow = ws.LastRowUsed()?.RowNumber() ?? 0;
            if (lastRow < HeaderRow) throw new InvalidDataException("The sheet is empty.");

            var map = MapHeaders(ws.Row(HeaderRow));
            ValidateHeaders(map);

            var rows = new List<PurchaseImportRow>();
            for (var r = HeaderRow + 1; r <= lastRow; r++)
            {
                var xlRow = ws.Row(r);
                if (IsBlank(xlRow, map)) continue;

                result.TotalRows++;
                if (result.TotalRows > PurchaseImportColumns.MaxDataRows)
                    throw new InvalidDataException(
                        $"The sheet has more than {PurchaseImportColumns.MaxDataRows} data rows. Split it into smaller files.");

                if (TryBuildRow(xlRow, r, map, out var row, out var error)) rows.Add(row!);
                else result.Issues.Add(new PurchaseImportIssue(r, error!));
            }
            return rows;
        }
    }

    private static Dictionary<string, int> MapHeaders(IXLRow headerRow)
    {
        var lookup = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var col in PurchaseImportColumns.All)
        {
            lookup[Normalize(col.Header)] = col.Key;
            foreach (var alias in col.Aliases) lookup[Normalize(alias)] = col.Key;
        }

        var map = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var cell in headerRow.CellsUsed())
        {
            if (lookup.TryGetValue(Normalize(cell.GetString()), out var key))
                map.TryAdd(key, cell.Address.ColumnNumber);
        }
        return map;
    }

    private static void ValidateHeaders(IReadOnlyDictionary<string, int> map)
    {
        var missing = PurchaseImportColumns.All
            .Where(c => c.Rule == PurchaseImportColumnRule.Required && !map.ContainsKey(c.Key))
            .Select(c => c.Header)
            .ToList();

        var identifiers = PurchaseImportColumns.All.Where(c => c.Rule == PurchaseImportColumnRule.Identifier).ToList();
        if (!identifiers.Any(c => map.ContainsKey(c.Key)))
            missing.Insert(0, string.Join(" or ", identifiers.Select(c => c.Header)));

        if (missing.Count > 0)
            throw new InvalidDataException(
                $"Missing required column(s): {string.Join(", ", missing)}. Use \"Download Template\" for the expected layout.");
    }

    private static bool IsBlank(IXLRow row, IReadOnlyDictionary<string, int> map)
        => map.Values.All(c => row.Cell(c).IsEmpty() || string.IsNullOrWhiteSpace(row.Cell(c).GetString()));

    private static bool TryBuildRow(IXLRow xlRow, int rowNumber, IReadOnlyDictionary<string, int> map,
                                    out PurchaseImportRow? row, out string? error)
    {
        row = null;
        var problems = new List<string>();

        var barcode = ReadText(xlRow, map, PurchaseImportColumns.Barcode);
        var name    = ReadText(xlRow, map, PurchaseImportColumns.ProductName);
        if (string.IsNullOrWhiteSpace(barcode) && string.IsNullOrWhiteSpace(name))
            problems.Add("product identifier (Barcode or ProductName) is empty");

        var qty  = ReadNumber(xlRow, map, PurchaseImportColumns.Quantity, problems, required: true);
        var rate = ReadNumber(xlRow, map, PurchaseImportColumns.PurchaseRate, problems, required: true);
        var free = ReadNumber(xlRow, map, PurchaseImportColumns.FreeQuantity, problems);
        var mrp  = ReadNumber(xlRow, map, PurchaseImportColumns.Mrp, problems);
        var gst  = ReadNumber(xlRow, map, PurchaseImportColumns.GstPercent, problems);
        var disc = ReadNumber(xlRow, map, PurchaseImportColumns.DiscountPercent, problems);
        var retail    = ReadNumber(xlRow, map, PurchaseImportColumns.RetailRate, problems);
        var wholesale = ReadNumber(xlRow, map, PurchaseImportColumns.WholesaleRate, problems);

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
            RowNumber       = rowNumber,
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

    // ── Cell readers ──────────────────────────────────────────────

    private static string? ReadText(IXLRow row, IReadOnlyDictionary<string, int> map, string key)
    {
        if (!map.TryGetValue(key, out var col)) return null;
        var cell = row.Cell(col);
        if (cell.IsEmpty()) return null;

        // Barcodes typed as numbers arrive as doubles: render without exponent / trailing ".0".
        if (cell.DataType == XLDataType.Number)
            return ((decimal)cell.GetDouble()).ToString("0.##########", CultureInfo.InvariantCulture);

        var text = cell.GetString().Trim();
        return text.Length == 0 ? null : text;
    }

    private static decimal? ReadNumber(IXLRow row, IReadOnlyDictionary<string, int> map, string key,
                                       ICollection<string> problems, bool required = false)
    {
        if (!map.TryGetValue(key, out var col))
            return null;

        var cell = row.Cell(col);
        if (cell.IsEmpty() || string.IsNullOrWhiteSpace(cell.GetString()))
        {
            if (required) problems.Add($"{key} is empty");
            return null;
        }

        if (cell.DataType == XLDataType.Number)
            return (decimal)cell.GetDouble();

        var text = cell.GetString().Replace("%", string.Empty).Replace(",", string.Empty).Trim();
        if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
            return value;

        problems.Add($"{key} \"{cell.GetString().Trim()}\" is not a number");
        return null;
    }

    private static string Normalize(string header)
    {
        var sb = new StringBuilder(header.Length);
        foreach (var ch in header)
            if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
        return sb.ToString();
    }

    // ═══════════════════════════════════════════════════════════════
    // PRODUCT RESOLUTION (existing products only)
    // ═══════════════════════════════════════════════════════════════

    private async Task<(Product? Product, string? Problem)> ResolveProductAsync(
        PurchaseImportRow row, IDictionary<string, Product?> cache)
    {
        if (!string.IsNullOrWhiteSpace(row.Barcode))
        {
            var key = "b:" + row.Barcode;
            if (!cache.TryGetValue(key, out var byCode))
            {
                byCode = await _productService.GetByBarcodeAsync(row.Barcode!);
                cache[key] = byCode;
            }
            if (byCode != null) return Accept(byCode);
        }

        if (!string.IsNullOrWhiteSpace(row.ProductName))
        {
            var name = row.ProductName!;
            var matches = await _productService.SearchAsync(name);
            var exact = matches.Where(p => string.Equals(p.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase)).ToList();
            if (exact.Count == 1) return Accept(exact[0]);
            if (exact.Count > 1) return (null, $"Product name \"{name}\" matches {exact.Count} products; use the Barcode column.");
        }

        var what = !string.IsNullOrWhiteSpace(row.Barcode) ? $"barcode \"{row.Barcode}\"" : $"name \"{row.ProductName}\"";
        return (null, $"No existing product found for {what}. Products are not created by import.");
    }

    private static (Product? Product, string? Problem) Accept(Product product)
        => product.IsActive ? (product, null) : (null, $"Product \"{product.Name}\" is inactive.");

    // ═══════════════════════════════════════════════════════════════
    // TEMPLATE
    // ═══════════════════════════════════════════════════════════════

    public void WriteTemplate(string path)
    {
        using var wb = new XLWorkbook();
        WriteDataSheet(wb.Worksheets.Add(PurchaseImportColumns.TemplateSheetName));
        WriteInstructionsSheet(wb.Worksheets.Add(PurchaseImportColumns.InstructionsSheetName));
        wb.SaveAs(path);
    }

    private static void WriteDataSheet(IXLWorksheet ws)
    {
        var cols = PurchaseImportColumns.All;
        for (var i = 0; i < cols.Count; i++)
        {
            var col = i + 1;
            var header = ws.Cell(HeaderRow, col);
            header.Value = cols[i].Header;
            header.Style.Font.Bold = true;
            header.Style.Fill.BackgroundColor = XLColor.FromHtml(
                cols[i].Rule == PurchaseImportColumnRule.Optional ? HeaderFillColor : RequiredFillColor);
            header.Style.Border.BottomBorder = XLBorderStyleValues.Thin;

            var example = ws.Cell(ExampleRow, col);
            if (cols[i].Key is PurchaseImportColumns.Barcode or PurchaseImportColumns.ProductName)
            {
                example.SetValue(cols[i].Example);                       // text: keep leading zeros
                example.Style.NumberFormat.Format = "@";
            }
            else example.SetValue(decimal.Parse(cols[i].Example, CultureInfo.InvariantCulture));

            ws.Column(col).Width = Math.Max(cols[i].Header.Length + 4, 14);
        }
        ws.SheetView.FreezeRows(HeaderRow);
    }

    private static void WriteInstructionsSheet(IXLWorksheet ws)
    {
        string[] heads = { "Column", "Rule", "Description" };
        for (var i = 0; i < heads.Length; i++)
        {
            var c = ws.Cell(1, i + 1);
            c.Value = heads[i];
            c.Style.Font.Bold = true;
            c.Style.Fill.BackgroundColor = XLColor.FromHtml(HeaderFillColor);
        }

        var row = 2;
        foreach (var col in PurchaseImportColumns.All)
        {
            ws.Cell(row, 1).Value = col.Header;
            ws.Cell(row, 2).Value = col.Rule switch
            {
                PurchaseImportColumnRule.Required   => "Required",
                PurchaseImportColumnRule.Identifier => "Barcode or ProductName",
                _                                   => "Optional",
            };
            ws.Cell(row, 3).Value = col.Description;
            row++;
        }

        row++;
        ws.Cell(row++, 1).Value = $"Rows are added to the purchase grid for review; nothing is saved until you save the bill. Max {PurchaseImportColumns.MaxDataRows} rows.";
        ws.Cell(row, 1).Value   = "Only existing products are matched. Unknown products are reported and skipped, never created. Delete the example row before importing.";
        ws.Column(1).Width = 20;
        ws.Column(2).Width = 24;
        ws.Column(3).Width = 80;
    }
}
