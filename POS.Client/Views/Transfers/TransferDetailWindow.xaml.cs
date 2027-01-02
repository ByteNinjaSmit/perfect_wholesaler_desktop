using System.Windows;
using POS.Client.Models;

namespace POS.Client.Views.Transfers;

// Read-only viewer for a single transfer. No edit / save; a completed one can be returned to the warehouse.
public partial class TransferDetailWindow : Window
{
    private readonly Func<Task<bool>>? _returnToWarehouse;

    /// <param name="returnToWarehouse">Given only to users who may return transfers; true = returned.</param>
    public TransferDetailWindow(TransferDetail detail, Func<Task<bool>>? returnToWarehouse = null)
    {
        InitializeComponent();
        DataContext = detail;
        ItemsGrid.ItemsSource = detail.Items;

        if (returnToWarehouse == null || !detail.CanReturn) return;
        _returnToWarehouse = returnToWarehouse;
        ReturnButton.Visibility = Visibility.Visible;
        HintText.Text = "Sent by mistake? Return to warehouse puts all the goods back.";
    }

    private async void Return_Click(object sender, RoutedEventArgs e)
    {
        if (_returnToWarehouse == null) return;
        ReturnButton.IsEnabled = false;   // one return per click
        if (await _returnToWarehouse()) Close();
        else ReturnButton.IsEnabled = true;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
