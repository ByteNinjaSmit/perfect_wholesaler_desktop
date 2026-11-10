using System.Windows;
using System.Windows.Controls;

namespace POS.Client.Views.Purchase;

/// <summary>80 mm thermal layout of a Purchase Invoice (DataContext = PurchasePrintData).</summary>
public partial class PurchaseInvoiceThermalDocument : UserControl
{
    public PurchaseInvoiceThermalDocument() => InitializeComponent();

    /// <summary>The visual that is printed / rendered to PDF.</summary>
    public FrameworkElement Root => PrintRoot;
}
