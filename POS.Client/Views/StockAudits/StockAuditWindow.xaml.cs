using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.StockAudits;

/// <summary>One line of the count sheet. Blank counted qty = "not audited" (left out of the audit).</summary>
public partial class CountRow : ObservableObject
{
    public string ProductId { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Barcode { get; init; } = string.Empty;
    public string Unit { get; init; } = string.Empty;
    public decimal SystemQty { get; init; }
    public decimal CostPrice { get; init; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Variance), nameof(VarianceText), nameof(VarianceValue), nameof(VarianceValueText), nameof(VarianceColor), nameof(IsCounted))]
    private decimal? _countedQty;

    public bool IsCounted => CountedQty.HasValue;
    public decimal Variance => (CountedQty ?? SystemQty) - SystemQty;
    public decimal VarianceValue => Math.Round(Variance * CostPrice, 2);
    public string VarianceText => !IsCounted ? string.Empty : Variance == 0 ? "0" : $"{Variance:+0.##;-0.##}";
    public string VarianceValueText => !IsCounted ? string.Empty : $"{VarianceValue:N2}";
    public string VarianceColor => !IsCounted || Variance == 0 ? "#444444" : Variance < 0 ? "#C62828" : "#1B7A33";
}

/// <summary>
/// New stock audit: load the system stock sheet for a location, type what was physically
/// counted, review shortage / excess value, then save (optionally correcting system stock).
/// The server re-reads system quantities at save time, so a stale sheet is harmless.
/// </summary>
public partial class StockAuditWindow : Window
{
    private readonly IStockAuditService _audits;
    private readonly IStockLocationProvider _locations;
    private readonly string? _preStore;
    private readonly ObservableCollection<CountRow> _rows = new();
    private readonly ICollectionView _view;

    public StockAuditWindow(IStockAuditService audits, IStockLocationProvider locations, string? preStore)
    {
        InitializeComponent();
        // USB reader chars always land in the count-sheet filter (barcode / name).
        POS.Client.Helpers.BarcodeScanCapture.Attach(this, FilterBox);

        _audits = audits;
        _locations = locations;
        _preStore = preStore;

        _view = CollectionViewSource.GetDefaultView(_rows);
        _view.Filter = o => o is CountRow r && MatchesFilter(r);
        SheetGrid.ItemsSource = _view;
        _rows.CollectionChanged += (_, _) => UpdateTotals();

        Loaded += async (_, _) => await LoadLocationsAsync();
        UpdateTotals();
    }

    private bool MatchesFilter(CountRow r)
    {
        var q = FilterBox?.Text?.Trim();
        if (string.IsNullOrEmpty(q)) return true;
        return r.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
            || r.Barcode.Contains(q, StringComparison.OrdinalIgnoreCase);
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
        catch (Exception ex) { DialogService.Error(ex.Message, "New Stock Audit"); }
    }

    private async void Load_Click(object sender, RoutedEventArgs e)
    {
        if (LocationCombo.SelectedItem is not StockLocation loc)
        {
            DialogService.Warning("Choose the location to audit.", "New Stock Audit");
            return;
        }
        if (_rows.Any(r => r.IsCounted) &&
            !DialogService.Confirm("Reloading the sheet will discard the counts you have typed. Continue?", "New Stock Audit"))
            return;

        LoadBtn.IsEnabled = false;
        try
        {
            var snapshot = await _audits.GetSnapshotAsync(loc.StoreId, loc.WarehouseId, null);
            foreach (var r in _rows) r.PropertyChanged -= OnRowChanged;
            _rows.Clear();
            foreach (var s in snapshot)
            {
                var row = new CountRow
                {
                    ProductId = s.ProductId, Name = s.Name, Barcode = s.Barcode, Unit = s.Unit,
                    SystemQty = s.SystemQty, CostPrice = s.CostPrice,
                };
                row.PropertyChanged += OnRowChanged;
                _rows.Add(row);
            }
            if (_rows.Count == 0)
                DialogService.Info("This location has no stock records to audit.", "New Stock Audit");
            LocationCombo.IsEnabled = false;
        }
        catch (Exception ex) { DialogService.Error(ex.Message, "New Stock Audit"); }
        finally { LoadBtn.IsEnabled = true; }
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CountRow.CountedQty)) UpdateTotals();
    }

    private void SheetGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e) =>
        Dispatcher.BeginInvoke(new Action(UpdateTotals), System.Windows.Threading.DispatcherPriority.Background);

    private void FilterBox_TextChanged(object sender, TextChangedEventArgs e) => _view?.Refresh();

    private void FillBlanks_Click(object sender, RoutedEventArgs e)
    {
        foreach (var r in _rows.Where(r => !r.IsCounted)) r.CountedQty = r.SystemQty;
    }

    private void ClearCounts_Click(object sender, RoutedEventArgs e)
    {
        foreach (var r in _rows) r.CountedQty = null;
    }

    private void UpdateTotals()
    {
        var counted = _rows.Where(r => r.IsCounted).ToList();
        var shortage = counted.Where(r => r.Variance < 0).Sum(r => -r.VarianceValue);
        var excess = counted.Where(r => r.Variance > 0).Sum(r => r.VarianceValue);
        var mismatches = counted.Count(r => r.Variance != 0);
        TotalsText.Text = $"Counted {counted.Count} of {_rows.Count} products  ·  {mismatches} mismatch(es)  ·  " +
                          $"Shortage ₹ {shortage:N2}  ·  Excess ₹ {excess:N2}  ·  Net ₹ {excess - shortage:N2}";
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        SheetGrid.CommitEdit(DataGridEditingUnit.Row, true);

        if (LocationCombo.SelectedItem is not StockLocation loc || _rows.Count == 0)
        {
            DialogService.Warning("Load the stock sheet first.", "New Stock Audit");
            return;
        }
        var counted = _rows.Where(r => r.IsCounted).ToList();
        if (counted.Any(r => r.CountedQty < 0))
        {
            DialogService.Warning("Counted quantity cannot be negative.", "New Stock Audit");
            return;
        }
        if (counted.Count == 0)
        {
            DialogService.Warning("Enter the counted quantity for at least one product.", "New Stock Audit");
            return;
        }

        var apply = ApplyCheck.IsChecked == true;
        var mismatches = counted.Count(r => r.Variance != 0);
        var msg = $"{counted.Count} product(s) counted, {mismatches} with a difference.\n\n" +
                  (apply ? "System stock WILL be corrected to match your count." : "Stock will NOT be changed (count recorded only).") +
                  "\n\nSave this audit?";
        if (!DialogService.Confirm(msg, "Confirm Stock Audit")) return;

        var req = new CreateStockAuditRequest
        {
            StoreId = loc.StoreId,
            WarehouseId = loc.WarehouseId,
            ApplyAdjustments = apply,
            Notes = string.IsNullOrWhiteSpace(NotesBox.Text) ? null : NotesBox.Text.Trim(),
            Items = counted.Select(r => new StockAuditLineRequest { ProductId = r.ProductId, CountedQty = r.CountedQty!.Value }).ToList(),
        };

        SaveBtn.IsEnabled = false;
        try
        {
            await _audits.CreateAsync(req);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "New Stock Audit");
            SaveBtn.IsEnabled = true;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
