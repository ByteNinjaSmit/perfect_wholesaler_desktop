namespace POS.Client.Models;

/// <summary>One validated data row of the purchase import workbook (pre product-resolution).</summary>
public sealed class PurchaseImportRow
{
    public int      RowNumber       { get; init; }
    public string?  Barcode         { get; init; }
    public string?  ProductName     { get; init; }
    public decimal  Quantity        { get; init; }
    public decimal  PurchaseRate    { get; init; }
    public decimal? FreeQuantity    { get; init; }
    public decimal? Mrp             { get; init; }
    public decimal? GstPercent      { get; init; }
    public decimal? DiscountPercent { get; init; }
    public decimal? RetailRate      { get; init; }
    public decimal? WholesaleRate   { get; init; }
}

/// <summary>A row that was skipped, with the Excel row number and why.</summary>
public sealed record PurchaseImportIssue(int RowNumber, string Reason);

/// <summary>A row matched to an existing product, ready to append to the purchase grid.</summary>
public sealed record PurchaseImportLine(PurchaseImportRow Row, Product Product);

/// <summary>Outcome of reading + resolving a workbook. No UI types.</summary>
public sealed class PurchaseImportResult
{
    public List<PurchaseImportLine>  Lines  { get; } = new();
    public List<PurchaseImportIssue> Issues { get; } = new();

    /// <summary>Non-blank data rows found in the sheet.</summary>
    public int TotalRows { get; set; }

    public int ImportedCount => Lines.Count;
    public int SkippedCount  => Issues.Count;
}
