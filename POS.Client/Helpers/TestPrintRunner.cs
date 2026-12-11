using System.Windows;
using POS.Client.Constants;
using POS.Client.Services.Labels;

namespace POS.Client.Helpers;

/// <summary>
/// Prints a marked sample bill through the real print window, so the test follows the
/// business's chosen template (thermal / A4) and this PC's printer settings (including the
/// document's own row) exactly as a real bill would; or the plain printer test page.
/// Nothing is saved to the server. Shared by Help ▸ Test Print and Settings ▸ Printer Settings.
/// </summary>
public static class TestPrintRunner
{
    private static readonly IReadOnlyDictionary<string, Action> Tests = new Dictionary<string, Action>
    {
        [TestPrintKinds.SaleInvoice] = () => Show(new Views.Sales.SalesInvoicePrintWindow(SampleBillFactory.SaleInvoice(),
            autoPrint: true, testPrint: true, docKey: PrintDocKeys.SaleInvoice)),
        [TestPrintKinds.WarehouseSale] = () => Show(new Views.Sales.SalesInvoicePrintWindow(SampleBillFactory.SaleInvoice(),
            autoPrint: true, testPrint: true, template: PrintTemplateSettings.WarehouseSale, docKey: PrintDocKeys.WarehouseSale)),
        [TestPrintKinds.FranchiseSale] = () => Show(new Views.Sales.SalesInvoicePrintWindow(SampleBillFactory.SaleInvoice(),
            autoPrint: true, testPrint: true, template: PrintTemplateSettings.FranchiseSale, docKey: PrintDocKeys.FranchiseSale)),
        [TestPrintKinds.Purchase] = () => Show(new Views.Purchase.PurchaseInvoicePrintWindow(SampleBillFactory.Purchase(),
            autoPrint: true, testPrint: true, docKey: PrintDocKeys.Purchase)),
        [TestPrintKinds.FranchisePurchase] = () => Show(new Views.Purchase.PurchaseInvoicePrintWindow(SampleBillFactory.Purchase(),
            autoPrint: true, testPrint: true, template: PrintTemplateSettings.FranchisePurchase, docKey: PrintDocKeys.FranchisePurchase)),
        [TestPrintKinds.SaleReturn] = () => Show(new Views.Sales.SaleReturnPrintWindow(SampleBillFactory.SaleReturn(),
            autoPrint: true, testPrint: true)),
        [TestPrintKinds.SaleRefund] = () => Show(new Views.Sales.SaleReturnPrintWindow(SampleBillFactory.SaleReturn(),
            autoPrint: true, testPrint: true, docKey: PrintDocKeys.SaleRefund)),
        [TestPrintKinds.PurchaseReturn] = () => Show(new Views.Purchase.PurchaseReturnPrintWindow(SampleBillFactory.PurchaseReturn(),
            autoPrint: true, testPrint: true)),
        [TestPrintKinds.BarcodeLabels] = () => BarcodeLabelPrinter.Print(new[] { SampleBillFactory.BarcodeLabel() },
            new LabelTemplateStore().GetDefault(), BarcodeLabelPrinter.DefaultBusinessName),
        [TestPrintKinds.PrinterPage] = () => PrintOutput.PrintTestPage(),
    };

    public static bool CanRun(string kind) => Tests.ContainsKey(kind);

    public static void Run(string? kind)
    {
        if (kind != null && Tests.TryGetValue(kind, out var test)) test();
        else PrintOutput.PrintTestPage();
    }

    private static void Show(Window preview)
    {
        preview.Owner = Application.Current.MainWindow;
        preview.Show();
    }
}
