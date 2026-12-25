namespace POS.Client.Models;

/// <summary>One validated data row of the stock reduction workbook (pre product-resolution).</summary>
public sealed class StockReductionImportRow
{
    public int     RowNumber   { get; init; }
    public string? Barcode     { get; init; }
    public string? ProductName { get; init; }
    public decimal Quantity    { get; init; }
}

/// <summary>A row matched to an existing product.</summary>
public sealed record StockReductionImportLine(StockReductionImportRow Row, Product Product);

/// <summary>Outcome of reading + resolving a workbook. No UI types.</summary>
public sealed class StockReductionImportResult : ImportResult
{
    public List<StockReductionImportLine> Lines { get; } = new();
}
