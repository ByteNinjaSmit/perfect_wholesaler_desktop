using System.Collections.Generic;
using System.Linq;
using System.Windows;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.DeadStock;

/// <summary>
/// Moves an in-stock dead-stock entry between locations (store ↔ warehouse ↔ store).
/// Partial quantity splits the entry; a full-quantity move relocates it in place.
/// </summary>
public partial class MoveDeadStockWindow : Window
{
    private readonly IDeadStockService _deadStock;
    private readonly IStoreService _stores;
    private readonly IWarehouseService _warehouse;
    private readonly DeadStockEntry _entry;
    private readonly bool _isSuperAdmin;

    private sealed class LocationChoice
    {
        public string Label { get; init; } = string.Empty;
        public string LocationType { get; init; } = DeadStockEnums.LocationStore;
        public string? Id { get; init; }
    }

    public MoveDeadStockWindow(
        IDeadStockService deadStock,
        IStoreService stores,
        IWarehouseService warehouse,
        DeadStockEntry entry,
        bool isSuperAdmin)
    {
        InitializeComponent();
        _deadStock = deadStock;
        _stores = stores;
        _warehouse = warehouse;
        _entry = entry;
        _isSuperAdmin = isSuperAdmin;

        ItemText.Text = $"{entry.ProductName}  •  {entry.Quantity:0.##} {entry.Unit} available";
        FromText.Text = $"From: {entry.LocationName}";
        QtyBox.Text = entry.Quantity.ToString("0.##");

        Loaded += async (_, _) => await LoadTargetsAsync();
    }

    private async Task LoadTargetsAsync()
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
                var storeList = await _stores.GetAllAsync();
                foreach (var s in storeList)
                    choices.Add(new LocationChoice { Label = $"🏪 {s.Name}", LocationType = DeadStockEnums.LocationStore, Id = s.Id });
            }
        }
        catch (Exception ex)
        {
            DialogService.Error($"Failed to load locations: {ex.Message}");
        }

        TargetCombo.ItemsSource = choices;
        TargetCombo.SelectedItem = choices.FirstOrDefault();
    }

    private async void Move_Click(object sender, RoutedEventArgs e)
    {
        if (TargetCombo.SelectedItem is not LocationChoice target)
        {
            DialogService.Warning("Select a target location.", "Move Dead Stock");
            return;
        }
        if (!decimal.TryParse(QtyBox.Text, out var qty) || qty <= 0)
        {
            DialogService.Warning("Enter a quantity greater than 0.", "Move Dead Stock");
            return;
        }
        if (qty > _entry.Quantity)
        {
            DialogService.Warning("Move quantity exceeds available quantity.", "Move Dead Stock");
            return;
        }

        var req = new MoveDeadStockRequest
        {
            TargetLocationType = target.LocationType,
            Quantity = qty,
            Note = string.IsNullOrWhiteSpace(NoteBox.Text) ? null : NoteBox.Text.Trim(),
        };
        if (target.LocationType == DeadStockEnums.LocationWarehouse)
            req.TargetWarehouseId = target.Id;
        else
            req.TargetStoreId = target.Id;

        MoveBtn.IsEnabled = false;
        try
        {
            await _deadStock.MoveAsync(_entry.Id, req);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "Move Dead Stock");
            MoveBtn.IsEnabled = true;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
