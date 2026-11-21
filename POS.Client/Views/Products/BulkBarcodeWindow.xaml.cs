using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;

namespace POS.Client.Views.Products;

/// <summary>
/// Bulk barcode printing: scope-aware inventory list (warehouse / store / user's store),
/// editable print quantity per row, label size and print name selectors.
/// </summary>
public partial class BulkBarcodeWindow : Window
{
    private readonly IInventoryService _inventoryService;
    private readonly IStoreService? _storeService;
    private readonly UserInfo? _user;
    private readonly bool _isSuperAdmin;

    private readonly ObservableCollection<BarcodeRowItem> _rows = new();
    private readonly ICollectionView _view;

    private string _resolvedPrintName = BarcodeLabelPrinter.DefaultBusinessName;
    private bool _suppressLocationChange;

    public BulkBarcodeWindow(
        IInventoryService inventoryService,
        UserInfo? user = null,
        IStoreService? storeService = null)
    {
        InitializeComponent();
        // USB reader chars always land in the product search box.
        POS.Client.Helpers.BarcodeScanCapture.Attach(this, TxtSearch);

        _inventoryService = inventoryService;
        _storeService     = storeService;
        _user             = user;
        _isSuperAdmin     = string.Equals(user?.Role, AppRoles.SuperAdmin, StringComparison.OrdinalIgnoreCase);

        CmbLabelSize.ItemsSource  = BarcodeLabelPrinter.LabelSizes;
        CmbLabelSize.SelectedIndex = 0;

        SetupPrintName();

        _view = CollectionViewSource.GetDefaultView(_rows);
        _view.Filter = FilterRow;
        GridProducts.ItemsSource = _view;

        Loaded += async (_, _) => await OnLoadedAsync();
    }

    // ── Print Name ────────────────────────────────────────────────────────────

    private void SetupPrintName()
    {
        CmbPrintName.Items.Add(new ComboBoxItem
        {
            Content = $"Business Name ({BarcodeLabelPrinter.DefaultBusinessName})",
            Tag     = BarcodeLabelPrinter.DefaultBusinessName
        });

        if (!_isSuperAdmin && !string.IsNullOrWhiteSpace(_user?.StoreName))
        {
            CmbPrintName.Items.Add(new ComboBoxItem
            {
                Content = $"Store Name ({_user.StoreName})",
                Tag     = _user.StoreName
            });
        }
        // Super admin store names appended async in LoadStoreNamesAsync

        CmbPrintName.SelectedIndex = 0;
        _resolvedPrintName = BarcodeLabelPrinter.DefaultBusinessName;
    }

    private async Task LoadStoreNamesAsync()
    {
        if (_storeService == null) return;
        try
        {
            var stores = await _storeService.GetAllAsync();
            foreach (var s in stores.Where(s => s.IsActive && !string.IsNullOrWhiteSpace(s.Name)))
            {
                CmbPrintName.Items.Add(new ComboBoxItem
                {
                    Content = $"Store: {s.Name}",
                    Tag     = s.Name
                });
            }
        }
        catch { /* silent */ }
    }

    private void CmbPrintName_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CmbPrintName.SelectedItem is ComboBoxItem item && item.Tag is string name)
            _resolvedPrintName = name;
    }

    // ── Location Scope (super admin only) ────────────────────────────────────

    private async Task LoadLocationsAsync()
    {
        _suppressLocationChange = true;
        try
        {
            LblLocation.Visibility = Visibility.Visible;
            CmbLocation.Visibility = Visibility.Visible;

            CmbLocation.Items.Add(InventoryLocationOption.Warehouse());

            if (_storeService != null)
            {
                var stores = await _storeService.GetAllAsync();
                foreach (var s in stores.Where(s => s.IsActive))
                    CmbLocation.Items.Add(InventoryLocationOption.ForStore(s));
            }

            CmbLocation.SelectedIndex = 0;
        }
        finally
        {
            _suppressLocationChange = false;
        }

        // Load inventory for the default location (Warehouse)
        await LoadInventoryAsync();
    }

    private void CmbLocation_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_suppressLocationChange)
            _ = LoadInventoryAsync();
    }

    // ── Inventory Loading ─────────────────────────────────────────────────────

    private async Task OnLoadedAsync()
    {
        if (_isSuperAdmin)
        {
            // Parallel: load locations + store names for print name dropdown
            await Task.WhenAll(LoadLocationsAsync(), LoadStoreNamesAsync());
        }
        else
        {
            await LoadInventoryAsync();
        }
    }

    private async Task LoadInventoryAsync()
    {
        _rows.Clear();
        UpdateTotal();

        string? storeId  = null;
        bool    warehouse = false;

        if (_isSuperAdmin)
        {
            if (CmbLocation.SelectedItem is InventoryLocationOption loc)
            {
                storeId   = loc.StoreId;
                warehouse = loc.IsWarehouse;
            }
            else
            {
                warehouse = true;
            }
        }
        else
        {
            storeId = _user?.StoreId;
        }

        try
        {
            int page = 1;
            while (true)
            {
                var result = await _inventoryService.GetInventoryAsync(
                    storeId:     storeId,
                    warehouse:   warehouse,
                    page:        page,
                    limit:       200);

                foreach (var item in result.Items)
                {
                    if (string.IsNullOrWhiteSpace(item.Barcode)) continue;
                    var row = new BarcodeRowItem(item);
                    row.PropertyChanged += Row_PropertyChanged;
                    _rows.Add(row);
                }

                if (page >= result.TotalPages || result.Items.Count == 0) break;
                page++;
            }

            _view.Refresh();
            UpdateTotal();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to load inventory: {ex.Message}",
                "Barcode", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // ── Search / Filter ───────────────────────────────────────────────────────

    private bool FilterRow(object obj)
    {
        if (obj is not BarcodeRowItem row) return false;
        var term = TxtSearch.Text?.Trim();
        if (string.IsNullOrEmpty(term)) return true;

        return row.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
            || row.Barcode.Contains(term, StringComparison.OrdinalIgnoreCase);
    }

    private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e) => _view.Refresh();

    // ── Totals / Qty ──────────────────────────────────────────────────────────

    private void Row_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BarcodeRowItem.Quantity))
            UpdateTotal();
    }

    private void UpdateTotal()
    {
        if (TxtTotalLabels == null) return;
        var total = _rows.Sum(r => r.Quantity > 0 ? r.Quantity : 0);
        TxtTotalLabels.Text = $"Total Labels: {total}";
    }

    // ── Button Handlers ───────────────────────────────────────────────────────

    private void BtnClear_Click(object sender, RoutedEventArgs e)
    {
        GridProducts.CommitEdit(DataGridEditingUnit.Row, true);
        foreach (var row in _rows) row.Quantity = 0;
        UpdateTotal();
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e) => Close();

    private void BtnPrint_Click(object sender, RoutedEventArgs e)
    {
        GridProducts.CommitEdit(DataGridEditingUnit.Row, true);

        if (CmbLabelSize.SelectedItem is not BarcodeLabelSize size) return;

        var labels = _rows.Where(r => r.Quantity > 0).Select(r => r.ToLabelItem());
        if (BarcodeLabelPrinter.Print(labels, size, _resolvedPrintName))
            Close();
    }
}
