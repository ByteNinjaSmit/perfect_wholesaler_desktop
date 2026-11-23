namespace POS.Client.Models.Labels;

/// <summary>
/// Available field types for barcode labels.
/// Cost fields (such as PurchaseRate) are strictly internal and must NEVER be added here.
/// </summary>
public enum LabelElementKind
{
    BusinessName,
    StoreName,
    ProductName,
    Barcode,
    BarcodeText,
    Mrp,
    RetailRate,
    WholesaleRate,
    Unit,
    HsnCode,
    GstPercent,
    Sku,
    CustomText,
    PackedDate
}
