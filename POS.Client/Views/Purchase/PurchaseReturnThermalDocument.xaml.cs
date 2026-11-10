using System.Windows;
using System.Windows.Controls;

namespace POS.Client.Views.Purchase;

/// <summary>80 mm thermal layout of a Purchase Return / debit note (DataContext = PurchaseReturnPrintData).</summary>
public partial class PurchaseReturnThermalDocument : UserControl
{
    public PurchaseReturnThermalDocument() => InitializeComponent();

    /// <summary>The visual that is printed / rendered to PDF.</summary>
    public FrameworkElement Root => PrintRoot;
}
