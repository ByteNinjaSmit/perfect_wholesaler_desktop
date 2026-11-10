using System.Windows;
using POS.Client.Models;

namespace POS.Client.Views.InventoryLoss;

public partial class InventoryLossDetailWindow : Window
{
    public InventoryLossDetailWindow(InventoryLossEntry loss)
    {
        InitializeComponent();
        TitleText.Text = $"📉  {loss.LossTypeLabel} — {loss.LocationName}";
        MetaText.Text = $"Date: {loss.DateDisplay}\n" +
                        $"Total: {loss.TotalQty:0.##} units · ₹ {loss.TotalValue:N2}\n" +
                        $"Reason: {(string.IsNullOrWhiteSpace(loss.Reason) ? "—" : loss.Reason)}";
        ItemsGrid.ItemsSource = loss.Items;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
