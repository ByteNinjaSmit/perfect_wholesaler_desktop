namespace POS.Client.Constants;

/// <summary>How a column participates in header validation.</summary>
public enum PurchaseImportColumnRule
{
    /// <summary>Column must exist and every data row must carry a value.</summary>
    Required,

    /// <summary>At least one identifier column (Barcode or ProductName) must exist and each row needs one value.</summary>
    Identifier,

    /// <summary>Column may be absent or blank; a present value is validated.</summary>
    Optional,
}

/// <summary>One column of the bulk purchase import workbook (single source of truth for header, aliases, template).</summary>
public sealed record PurchaseImportColumn(
    string Key,
    string Header,
    PurchaseImportColumnRule Rule,
    string Description,
    string Example,
    params string[] Aliases);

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
    public const string InstructionsSheetName = "Instructions";
    public const string TemplateFileName      = "PurchaseImportTemplate.xlsx";
    public const string ExcelExtension        = ".xlsx";
    public const string ExcelFilter           = "Excel workbook (*.xlsx)|*.xlsx";

    /// <summary>Hard cap on data rows per import (each row costs a product lookup).</summary>
    public const int MaxDataRows = 500;

    /// <summary>How many per-row problems the summary popup lists before collapsing the rest.</summary>
    public const int MaxIssuesShown = 10;

    public const decimal MaxPercent = 100m;

    public static readonly IReadOnlyList<PurchaseImportColumn> All = new[]
    {
        new PurchaseImportColumn(Barcode, "Barcode", PurchaseImportColumnRule.Identifier,
            "Product barcode / code (exact match). Required unless ProductName is given.",
            "8901234567890", "ProductCode", "Code", "SKU", "ItemCode"),
        new PurchaseImportColumn(ProductName, "ProductName", PurchaseImportColumnRule.Identifier,
            "Exact product name. Used only when Barcode is blank or not found.",
            "Sample Product 500g", "Product", "Name", "ItemName", "Item"),
        new PurchaseImportColumn(Quantity, "Quantity", PurchaseImportColumnRule.Required,
            "Purchased quantity, greater than 0.",
            "24", "Qty"),
        new PurchaseImportColumn(PurchaseRate, "PurchaseRate", PurchaseImportColumnRule.Required,
            "Purchase rate per unit BEFORE GST (0 or more).",
            "85.50", "Rate", "CostRate", "PurchasePrice"),
        new PurchaseImportColumn(FreeQuantity, "FreeQuantity", PurchaseImportColumnRule.Optional,
            "Free / scheme quantity (0 or more).",
            "2", "FreeQty", "Free"),
        new PurchaseImportColumn(Mrp, "MRP", PurchaseImportColumnRule.Optional,
            "Maximum retail price. Blank keeps the product's current MRP.",
            "120"),
        new PurchaseImportColumn(GstPercent, "GstPercent", PurchaseImportColumnRule.Optional,
            "GST % (0-100). Blank keeps the product's GST %.",
            "12", "TaxPercent", "Tax", "GST", "TaxRate"),
        new PurchaseImportColumn(DiscountPercent, "DiscountPercent", PurchaseImportColumnRule.Optional,
            "Supplier discount % on the purchase rate (0-100).",
            "5", "Discount", "Disc"),
        new PurchaseImportColumn(RetailRate, "RetailRate", PurchaseImportColumnRule.Optional,
            "Selling (retail) rate. Blank keeps the product's current retail rate.",
            "110"),
        new PurchaseImportColumn(WholesaleRate, "WholesaleRate", PurchaseImportColumnRule.Optional,
            "Wholesale rate. Blank keeps the product's current wholesale rate.",
            "105"),
    };
}
