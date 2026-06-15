using System.Windows;
using System.Windows.Input;
using POS.Client.Models;

namespace POS.Client.Views.Sales;

// Read-only detail viewer. Only action is Close (Cancel button / Esc).
public partial class SaleReturnViewWindow : Window
{
    public SaleReturnViewWindow(SaleReturnDetail detail)
    {
        InitializeComponent();
        DataContext = detail;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Close(); e.Handled = true; }
        base.OnPreviewKeyDown(e);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
