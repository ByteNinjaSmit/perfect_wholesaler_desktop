using System.Windows;
using POS.Client.Constants;

namespace POS.Client.Helpers;

/// <summary>
/// Prints a marked sample bill through the real print window, so the test follows the
/// business's chosen template (thermal / A4) and this PC's printer settings exactly as a
/// real bill would; or the plain printer test page. Nothing is saved to the server.
/// Shared by Help ▸ Test Print and Settings ▸ Printer Settings.
/// </summary>
public static class TestPrintRunner
{
    public static void Run(string? kind)
    {
        Window? preview = kind switch
        {
            TestPrintKinds.SaleInvoice    => new Views.Sales.SalesInvoicePrintWindow(SampleBillFactory.SaleInvoice(), autoPrint: true, testPrint: true),
            TestPrintKinds.SaleReturn     => new Views.Sales.SaleReturnPrintWindow(SampleBillFactory.SaleReturn(), autoPrint: true, testPrint: true),
            TestPrintKinds.Purchase       => new Views.Purchase.PurchaseInvoicePrintWindow(SampleBillFactory.Purchase(), autoPrint: true, testPrint: true),
            TestPrintKinds.PurchaseReturn => new Views.Purchase.PurchaseReturnPrintWindow(SampleBillFactory.PurchaseReturn(), autoPrint: true, testPrint: true),
            _ => null,
        };

        if (preview is null)
        {
            PrintOutput.PrintTestPage();
            return;
        }

        preview.Owner = Application.Current.MainWindow;
        preview.Show();
    }
}
