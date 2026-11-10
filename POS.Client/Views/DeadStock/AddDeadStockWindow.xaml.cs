using System.Collections.Generic;
using System.Linq;
using System.Windows;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.Views.Products;

namespace POS.Client.Views.DeadStock;

/// <summary>
/// Manual "Add Dead Stock" entry dialog. No barcode scan — the operator picks the
/// product directly. Location scope follows the signed-in user's RBAC scope.
/// </summary>
public partial class AddDeadStockWindow : Window
{
    private readonly IDeadStockService _deadStock;
    private readonly IProductService _products;
    private readonly IStoreService _stores;
    private readonly IWarehouseService _warehouse;
    private readonly bool _isSuperAdmin;
    private readonly string? _preselectedStoreId;
    private readonly bool _preferWarehouse;

    private Product? _selectedProduct;

    // Location dropdown item: carries the resolved id + scope for the request.
    private sealed class LocationChoice
    {
        public string Label { get; init; } = string.Empty;
        public string LocationType { get; init; } = DeadStockEnums.LocationStore;
        public string? Id { get; init; }
    }

    public AddDeadStockWindow(
        IDeadStockService deadStock,
        IProductService products,
        IStoreService stores,
        IWarehouseService warehouse,
        bool isSuperAdmin,
        string? preselectedStoreId,
        bool preferWarehouse)
    {
        InitializeComponent();
        _deadStock = deadStock;
        _products = products;
        _stores = stores;
        _warehouse = warehouse;
        _isSuperAdmin = isSuperAdmin;
        _preselectedStoreId = preselectedStoreId;
        _preferWarehouse = preferWarehouse;

        ReasonCombo.ItemsSource = DeadStockEnums.ReasonOptions;
        ReasonCombo.SelectionChanged += (_, _) => ApplyDeductDefault();
        ReasonCombo.SelectedIndex = 0;
        ConditionCombo.ItemsSource = DeadStockEnums.ConditionOptions;
        ConditionCombo.SelectedIndex = 0;

        Loaded += async (_, _) => await LoadLocationsAsync();
    }

    private async Task LoadLocationsAsync()
    {
        var choices = new List<LocationChoice>();
        try
        {
            if (_isSuperAdmin)
            {
                var wh = await _warehouse.GetAsync();
                if (wh != null && !string.IsNullOrEmpty(wh.Id))
                    choices.Add(new LocationChoice { Label = $"🏬 {wh.Name}", LocationType = DeadStockEnums.LocationWarehouse, Id = wh.Id });

                var storeList = await _stores.GetAllAsync();
                foreach (var s in storeList)
                    choices.Add(new LocationChoice { Label = $"🏪 {s.Name}", LocationType = DeadStockEnums.LocationStore, Id = s.Id });
            }
            else
            {
                // Store user — backend pins to their store regardless; show a fixed row.
                choices.Add(new LocationChoice
                {
                    Label = "🏪 My Store",
                    LocationType = DeadStockEnums.LocationStore,
                    Id = _preselectedStoreId,
                });
            }
        }
        catch (Exception ex)
        {
            DialogService.Error($"Failed to load locations: {ex.Message}");
        }

        LocationCombo.ItemsSource = choices;
        // Pre-select per the screen's current scope.
        var preselect = choices.FirstOrDefault(c =>
            _preferWarehouse
                ? c.LocationType == DeadStockEnums.LocationWarehouse
                : !string.IsNullOrEmpty(_preselectedStoreId) && c.Id == _preselectedStoreId);
        LocationCombo.SelectedItem = preselect ?? choices.FirstOrDefault();
    }

    private void PickProduct_Click(object sender, RoutedEventArgs e)
    {
        var picker = new ProductPickerWindow(_products) { Owner = this };
        if (picker.ShowDialog() == true && picker.SelectedProduct != null)
        {
            _selectedProduct = picker.SelectedProduct;
            ProductBox.Text = string.IsNullOrWhiteSpace(_selectedProduct.Barcode)
                ? _selectedProduct.Name
                : $"{_selectedProduct.Name}  ({_selectedProduct.Barcode})";
            // Cost is left for the server to default (warehouse FIFO/average cost) —
            // the product master only carries selling rates, never purchase cost.
        }
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedProduct == null)
        {
            DialogService.Warning("Pick a product first.", "Add Dead Stock");
            return;
        }
        if (LocationCombo.SelectedItem is not LocationChoice loc)
        {
            DialogService.Warning("Select a location.", "Add Dead Stock");
            return;
        }
        if (!decimal.TryParse(QtyBox.Text, out var qty) || qty <= 0)
        {
            DialogService.Warning("Enter a quantity greater than 0.", "Add Dead Stock");
            return;
        }
        decimal.TryParse(CostBox.Text, out var cost);
        if (cost < 0) cost = 0;

        var req = new CreateDeadStockRequest
        {
            LocationType = loc.LocationType,
            ProductId = _selectedProduct.Id,
            Quantity = qty,
            CostPrice = cost,
            Reason = (ReasonCombo.SelectedItem as DeadStockEnums.Option)?.Value ?? "damaged",
            Condition = (ConditionCombo.SelectedItem as DeadStockEnums.Option)?.Value ?? "damaged",
            DeductFromInventory = DeductCheck.IsChecked == true,
            Note = string.IsNullOrWhiteSpace(NoteBox.Text) ? null : NoteBox.Text.Trim(),
        };
        if (loc.LocationType == DeadStockEnums.LocationWarehouse)
            req.WarehouseId = loc.Id;
        else
            req.StoreId = loc.Id;

        SaveBtn.IsEnabled = false;
        try
        {
            await _deadStock.CreateAsync(req);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "Add Dead Stock");
            SaveBtn.IsEnabled = true;
        }
    }

    /// <summary>
    /// Goods that are physically unfit for sale (damaged, expired, defective...) must also leave
    /// sellable stock, otherwise they can still be billed. Pre-tick the box for those reasons;
    /// the user can still untick it (e.g. an obsolete-but-sellable line).
    /// </summary>
    private void ApplyDeductDefault()
    {
        var reason = (ReasonCombo.SelectedItem as DeadStockEnums.Option)?.Value;
        DeductCheck.IsChecked = DeadStockEnums.UnsellableReasons.Contains(reason ?? string.Empty);
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
