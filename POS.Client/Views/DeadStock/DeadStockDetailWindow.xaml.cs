using System.Windows;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.DeadStock;

/// <summary>Read-only detail + audit history for a single dead-stock entry.</summary>
public partial class DeadStockDetailWindow : Window
{
    private readonly IDeadStockService _deadStock;
    private readonly string _id;

    public DeadStockDetailWindow(IDeadStockService deadStock, string id)
    {
        InitializeComponent();
        _deadStock = deadStock;
        _id = id;
        Loaded += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            var detail = await _deadStock.GetByIdAsync(_id);
            if (detail == null)
            {
                DialogService.Warning("Entry not found.", "Dead Stock");
                Close();
                return;
            }
            DataContext = detail;
            HistoryGrid.ItemsSource = detail.History;
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "Dead Stock");
            Close();
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
