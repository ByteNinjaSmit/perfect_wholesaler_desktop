namespace POS.Client.Constants;

/// <summary>Column + template definition for "Import stock reduction from Excel".</summary>
public static class StockReductionImportColumns
{
    public const string Barcode     = "Barcode";
    public const string ProductName = "ProductName";
    public const string Quantity    = "Quantity";

    public const string TemplateSheetName = "Stock Reduction";
    public const string TemplateFileName  = "StockReductionImportTemplate.xlsx";

    public static readonly IReadOnlyList<ImportColumn> All = new[]
    {
        new ImportColumn(Barcode, "Barcode", ImportColumnRule.Identifier,
            "Product barcode / code (exact match). Required unless ProductName is given.",
            "8901234567890", "ProductCode", "Code", "SKU", "ItemCode"),
        new ImportColumn(ProductName, "ProductName", ImportColumnRule.Identifier,
            "Exact product name. Used only when Barcode is blank or not found.",
            "Sample Product 500g", "Product", "Name", "ItemName", "Item"),
        new ImportColumn(Quantity, "Quantity", ImportColumnRule.Required,
            "Quantity to remove from stock, greater than 0.",
            "24", "Qty"),
    };
}
