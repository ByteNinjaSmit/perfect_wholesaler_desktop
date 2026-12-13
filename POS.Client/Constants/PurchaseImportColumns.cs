namespace POS.Client.Constants;

/// <summary>
/// Column + template definition for "Import purchase items from Excel". Header matching is
/// case/space/punctuation-insensitive and also accepts the aliases listed here. Every column maps to a
/// field the purchase screen / create-purchase request really supports (see PurchaseViewModel).
/// </summary>
public static class PurchaseImportColumns
{
    public const string Barcode        = "Barcode";
    public const string ProductName    = "ProductName";
    public const string Quantity       = "Quantity";
    public const string PurchaseRate   = "PurchaseRate";
    public const string FreeQuantity   = "FreeQuantity";
    public const string Mrp            = "MRP";
    public const string GstPercent     = "GstPercent";
    public const string DiscountPercent = "DiscountPercent";
    public const string RetailRate     = "RetailRate";
    public const string WholesaleRate  = "WholesaleRate";

    public const string TemplateSheetName     = "Purchase Items";
    public const string InstructionsSheetName = ImportDefaults.InstructionsSheetName;
    public const string TemplateFileName      = "PurchaseImportTemplate.xlsx";
    public const string ExcelExtension        = ".xlsx";
    public const string ExcelFilter           = ImportDefaults.ExcelFilter;

    /// <summary>Hard cap on data rows per import (each row costs a product lookup).</summary>
    public const int MaxDataRows = 500;

    /// <summary>How many per-row problems the summary popup lists before collapsing the rest.</summary>
    public const int MaxIssuesShown = ImportDefaults.MaxIssuesShown;

    public const decimal MaxPercent = 100m;

    public static readonly IReadOnlyList<ImportColumn> All = new[]
    {
        new ImportColumn(Barcode, "Barcode", ImportColumnRule.Identifier,
            "Product barcode / code (exact match). Required unless ProductName is given.",
            "8901234567890", "ProductCode", "Code", "SKU", "ItemCode"),
        new ImportColumn(ProductName, "ProductName", ImportColumnRule.Identifier,
            "Exact product name. Used only when Barcode is blank or not found.",
            "Sample Product 500g", "Product", "Name", "ItemName", "Item"),
        new ImportColumn(Quantity, "Quantity", ImportColumnRule.Required,
            "Purchased quantity, greater than 0.",
            "24", "Qty"),
        new ImportColumn(PurchaseRate, "PurchaseRate", ImportColumnRule.Required,
            "Purchase rate per unit BEFORE GST (0 or more).",
            "85.50", "Rate", "CostRate", "PurchasePrice"),
        new ImportColumn(FreeQuantity, "FreeQuantity", ImportColumnRule.Optional,
            "Free / scheme quantity (0 or more).",
            "2", "FreeQty", "Free"),
        new ImportColumn(Mrp, "MRP", ImportColumnRule.Optional,
            "Maximum retail price. Blank keeps the product's current MRP.",
            "120"),
        new ImportColumn(GstPercent, "GstPercent", ImportColumnRule.Optional,
            "GST % (0-100). Blank keeps the product's GST %.",
            "12", "TaxPercent", "Tax", "GST", "TaxRate"),
        new ImportColumn(DiscountPercent, "DiscountPercent", ImportColumnRule.Optional,
            "Supplier discount % on the purchase rate (0-100).",
            "5", "Discount", "Disc"),
        new ImportColumn(RetailRate, "RetailRate", ImportColumnRule.Optional,
            "Selling (retail) rate. Blank keeps the product's current retail rate.",
            "110"),
        new ImportColumn(WholesaleRate, "WholesaleRate", ImportColumnRule.Optional,
            "Wholesale rate. Blank keeps the product's current wholesale rate.",
            "105"),
    };
}
