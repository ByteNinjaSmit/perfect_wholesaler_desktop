using System.Windows;
using System.Windows.Controls;

namespace POS.Client.Views.Sales;

/// <summary>A5 portrait layout of a Sale Invoice (DataContext = SalesPrintData).</summary>
public partial class SaleInvoiceA5Document : UserControl
{
    public SaleInvoiceA5Document() => InitializeComponent();

    /// <summary>The visual that is printed / rendered to PDF.</summary>
    public FrameworkElement Root => PrintRoot;
}
