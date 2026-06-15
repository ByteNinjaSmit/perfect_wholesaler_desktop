using System.Windows;
using POS.Client.Models;

namespace POS.Client.Views.Transfers;

// Read-only viewer for a single transfer. No edit / save — only Cancel closes it.
public partial class TransferDetailWindow : Window
{
    public TransferDetailWindow(TransferDetail detail)
    {
        InitializeComponent();
        DataContext = detail;
        ItemsGrid.ItemsSource = detail.Items;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
