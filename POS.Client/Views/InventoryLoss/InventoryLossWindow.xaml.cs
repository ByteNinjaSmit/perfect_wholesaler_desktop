using System.Linq;
using System.Windows;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.InventoryLoss;

/// <summary>
/// Write off stock. Store users are pinned to their own store; super admin picks
/// the warehouse or any store. Quantity/value rules are enforced by the server.
/// </summary>
public partial class InventoryLossWindow : Window
{
    private readonly IInventoryLossService _losses;
    private readonly IStockLocationProvider _locations;
    private readonly string? _preStore;

    public InventoryLossWindow(
        IInventoryLossService losses, IProductService products, IStockLocationProvider locations, string? preStore)
    {
        InitializeComponent();
        _losses = losses;
        _locations = locations;
        _preStore = preStore;

        LinesControl.ProductService = products;
        TypeCombo.ItemsSource = BusinessOpsEnums.LossTypeOptions;
        TypeCombo.SelectedIndex = 0;
        Loaded += async (_, _) => await LoadLocationsAsync();
    }

    private async Task LoadLocationsAsync()
    {
        try
        {
            var list = await _locations.GetForCurrentUserAsync();
            LocationCombo.ItemsSource = list;
            LocationCombo.SelectedItem = list.FirstOrDefault(l => !l.IsWarehouse && l.Id == _preStore)
                                         ?? list.FirstOrDefault();
            if (list.Count == 1) LocationCombo.IsEnabled = false;
        }
        catch (Exception ex) { DialogService.Error(ex.Message, "Record Inventory Loss"); }
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        LinesControl.CommitEdits();

        if (LocationCombo.SelectedItem is not StockLocation location)
        {
            DialogService.Warning("Choose where the stock was lost.", "Record Inventory Loss");
            return;
        }
        var lines = LinesControl.Lines.Where(l => l.Qty > 0).ToList();
        if (lines.Count == 0)
        {
            DialogService.Warning("Add at least one product with a quantity above 0.", "Record Inventory Loss");
            return;
        }

        var req = new CreateInventoryLossRequest
        {
            StoreId = location.StoreId,
            WarehouseId = location.WarehouseId,
            LossType = (TypeCombo.SelectedItem as BusinessOpsEnums.Option)?.Value ?? "damaged",
            Reason = string.IsNullOrWhiteSpace(ReasonBox.Text) ? null : ReasonBox.Text.Trim(),
            Items = lines.Select(l => new InventoryLossLineRequest { ProductId = l.ProductId, Qty = l.Qty }).ToList(),
        };

        var summary = $"{lines.Count} product(s), {lines.Sum(l => l.Qty):0.##} units from {location.Name}.\n\nStock will be deducted now. Continue?";
        if (!DialogService.Confirm(summary, "Confirm Inventory Loss")) return;

        SaveBtn.IsEnabled = false;
        try
        {
            await _losses.CreateAsync(req);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "Record Inventory Loss");
            SaveBtn.IsEnabled = true;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
