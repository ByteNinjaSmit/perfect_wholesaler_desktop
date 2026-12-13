namespace POS.Client.Constants;

/// <summary>Column + template definition for "Import opening stock from Excel".</summary>
public static class OpeningStockImportColumns
{
    public const string Barcode       = "Barcode";
    public const string ProductName   = "ProductName";
    public const string Quantity      = "Quantity";
    public const string PurchaseRate  = "PurchaseRate";
    public const string Mrp           = "MRP";
    public const string RetailRate    = "RetailRate";
    public const string WholesaleRate = "WholesaleRate";

    public const string TemplateSheetName = "Opening Stock";
    public const string TemplateFileName  = "OpeningStockImportTemplate.xlsx";

    public static readonly IReadOnlyList<ImportColumn> All = new[]
    {
        new ImportColumn(Barcode, "Barcode", ImportColumnRule.Identifier,
            "Product barcode / code (exact match). Required unless ProductName is given.",
            "8901234567890", "ProductCode", "Code", "SKU", "ItemCode"),
        new ImportColumn(ProductName, "ProductName", ImportColumnRule.Identifier,
            "Exact product name. Used only when Barcode is blank or not found.",
            "Sample Product 500g", "Product", "Name", "ItemName", "Item"),
        new ImportColumn(Quantity, "Quantity", ImportColumnRule.Required,
            "Stock on hand, greater than 0.",
            "24", "Qty"),
        new ImportColumn(PurchaseRate, "PurchaseRate", ImportColumnRule.Optional,
            "Cost rate per unit, greater than 0. Blank uses the rate the screen prefills.",
            "85.50", "Rate", "CostRate", "PurchasePrice"),
        new ImportColumn(Mrp, "MRP", ImportColumnRule.Optional,
            "Maximum retail price. Blank keeps the product's current MRP.",
            "120"),
        new ImportColumn(RetailRate, "RetailRate", ImportColumnRule.Optional,
            "Retail rate, not above MRP. Blank keeps the product's current retail rate.",
            "110"),
        new ImportColumn(WholesaleRate, "WholesaleRate", ImportColumnRule.Optional,
            "Wholesale rate, not above MRP. Blank keeps the product's current wholesale rate.",
            "105"),
    };
}
