using POS.Client.Helpers;

namespace POS.Client.Constants;

/// <summary>Keys of the documents that have their own row in Settings ▸ Printer Settings (and in print-settings.json).</summary>
public static class PrintDocKeys
{
    public const string SaleInvoice = "sale_invoice";
    public const string WarehouseSale = "warehouse_sale";
    public const string FranchiseSale = "franchise_sale";
    public const string FranchisePurchase = "franchise_purchase";
    public const string Purchase = "purchase";
    public const string SaleReturn = "sale_return";
    public const string PurchaseReturn = "purchase_return";
    public const string SaleRefund = "sale_refund";
    public const string SalarySlip = "salary_slip";
    public const string BarcodeLabels = "barcode_labels";
    public const string PartyStatement = "party_statement";
    public const string BranchStatement = "branch_statement";
    public const string FranchiseReport = "franchise_report";
}

public enum PrintDocGroup
{
    Bills,
    Labels,
    Reports,
}

/// <param name="Template">Business print template the document follows; null = fixed paper (<paramref name="FixedPaper"/>).</param>
/// <param name="CanChooseDirect">
/// False for documents that never open the Windows print window (bills, report previews), so there is nothing to choose.
/// </param>
public sealed record PrintDocEntry(
    string Key,
    string Label,
    PrintDocGroup Group,
    string? TestKind = null,
    Func<string>? Template = null,
    string FixedPaper = "A4",
    bool CanChooseDirect = false);

public static class PrintDocCatalog
{
    private const string LabelPaper = "Label size";

    public static IReadOnlyList<PrintDocEntry> All { get; } = new PrintDocEntry[]
    {
        new(PrintDocKeys.SaleInvoice, "Sale Invoice", PrintDocGroup.Bills, TestPrintKinds.SaleInvoice, () => PrintTemplateSettings.SaleInvoice),
        new(PrintDocKeys.WarehouseSale, "Warehouse Sale", PrintDocGroup.Bills, TestPrintKinds.WarehouseSale, () => PrintTemplateSettings.WarehouseSale),
        new(PrintDocKeys.FranchiseSale, "Franchise Sale", PrintDocGroup.Bills, TestPrintKinds.FranchiseSale, () => PrintTemplateSettings.FranchiseSale),
        new(PrintDocKeys.FranchisePurchase, "Franchise Purchase", PrintDocGroup.Bills, TestPrintKinds.FranchisePurchase, () => PrintTemplateSettings.FranchisePurchase),
        new(PrintDocKeys.Purchase, "Purchase", PrintDocGroup.Bills, TestPrintKinds.Purchase, () => PrintTemplateSettings.Purchase),
        new(PrintDocKeys.SaleReturn, "Sale Return", PrintDocGroup.Bills, TestPrintKinds.SaleReturn, () => PrintTemplateSettings.SaleReturn),
        new(PrintDocKeys.PurchaseReturn, "Purchase Return", PrintDocGroup.Bills, TestPrintKinds.PurchaseReturn, () => PrintTemplateSettings.PurchaseReturn),
        new(PrintDocKeys.SaleRefund, "Sale Refund", PrintDocGroup.Bills, TestPrintKinds.SaleRefund, () => PrintTemplateSettings.SaleReturn),
        new(PrintDocKeys.SalarySlip, "Salary Slip", PrintDocGroup.Bills, CanChooseDirect: true),
        new(PrintDocKeys.BarcodeLabels, "Barcode Labels", PrintDocGroup.Labels, TestPrintKinds.BarcodeLabels, FixedPaper: LabelPaper, CanChooseDirect: true),
        new(PrintDocKeys.PartyStatement, "Party Statement", PrintDocGroup.Reports),
        new(PrintDocKeys.BranchStatement, "Branch Statement", PrintDocGroup.Reports),
        new(PrintDocKeys.FranchiseReport, "Franchise Report", PrintDocGroup.Reports),
    };
}
