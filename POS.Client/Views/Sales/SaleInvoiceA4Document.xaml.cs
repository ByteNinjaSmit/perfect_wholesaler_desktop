using System.Windows;
using System.Windows.Controls;

namespace POS.Client.Views.Sales;

/// <summary>A4 portrait layout of a Sale Invoice (DataContext = SalesPrintData).</summary>
public partial class SaleInvoiceA4Document : UserControl
{
    public SaleInvoiceA4Document() => InitializeComponent();

    /// <summary>The visual that is printed / rendered to PDF.</summary>
    public FrameworkElement Root => PrintRoot;
}
