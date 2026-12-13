namespace POS.Client.Models;

/// <summary>One validated data row of the opening stock workbook (pre product-resolution).</summary>
public sealed class OpeningStockImportRow
{
    public int      RowNumber     { get; init; }
    public string?  Barcode       { get; init; }
    public string?  ProductName   { get; init; }
    public decimal  Quantity      { get; init; }
    public decimal? PurchaseRate  { get; init; }
    public decimal? Mrp           { get; init; }
    public decimal? RetailRate    { get; init; }
    public decimal? WholesaleRate { get; init; }
}

/// <summary>A row matched to an existing product.</summary>
public sealed record OpeningStockImportLine(OpeningStockImportRow Row, Product Product);

/// <summary>Outcome of reading + resolving a workbook. No UI types.</summary>
public sealed class OpeningStockImportResult : ImportResult
{
    public List<OpeningStockImportLine> Lines { get; } = new();
}
