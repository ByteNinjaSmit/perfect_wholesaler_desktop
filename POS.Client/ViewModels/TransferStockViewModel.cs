using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;

namespace POS.Client.ViewModels;

// Stock Transfer screen — moves stock from the central warehouse into a store.
//   Source : central warehouse (resolved once at init)
//   Target : a store the user selects
//   Flow   : create → dispatch → complete (or cancel), driven from the history grid.
//            A completed transfer can be returned to the warehouse (head office only).
public partial class TransferStockViewModel : BaseViewModel, IExportableList
{
    private readonly ITransferService _transferService;
    private readonly IInventoryService _inventoryService;
    private readonly IProductService _productService;
    private readonly IStoreService _storeService;
    private readonly IPermissionService _permissions;
    private readonly ITabularExportService _exporter;

    private const int HistoryPageSize = 30;
    private const int ProductSearchLimit = 40;
    private bool _initialized;

    // Debounce: fire the live search shortly after the last keystroke, not on every char.
    private readonly System.Windows.Threading.DispatcherTimer _searchDebounce;
    private int _searchToken;

    // ── Source / target ────────────────────────────────────────────────
    [ObservableProperty] private Warehouse? _warehouse;
    [ObservableProperty] private string _warehouseName = "Warehouse (Central)";
    [ObservableProperty] private Store? _selectedStore;

    // ── Product search (warehouse stock) ───────────────────────────────
    [ObservableProperty] private string _productSearch = string.Empty;
    [ObservableProperty] private InventoryItem? _selectedSearchResult;
    [ObservableProperty] private bool _isSearchEmpty;

    // ── Cart ───────────────────────────────────────────────────────────
    [ObservableProperty] private string _notes = string.Empty;
    [ObservableProperty] private decimal _totalQty;
    [ObservableProperty] private decimal _totalAmount;
    [ObservableProperty] private bool _isCartEmpty = true;

    // ── History ────────────────────────────────────────────────────────
    [ObservableProperty] private TransferStatusFilter? _selectedStatusFilter;
    [ObservableProperty] private int _currentPage = 1;
    [ObservableProperty] private int _totalPages = 1;
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private bool _hasNextPage;
    [ObservableProperty] private bool _hasPrevPage;
    [ObservableProperty] private bool _isHistoryEmpty;

    public ObservableCollection<Store> Stores { get; } = new();
    public ObservableCollection<InventoryItem> SearchResults { get; } = new();
    public ObservableCollection<TransferCartLine> Cart { get; } = new();
    public ObservableCollection<TransferListItem> Transfers { get; } = new();

    public List<TransferStatusFilter> StatusFilters { get; } = new()
    {
        new("All", null),
        StatusFilterFor(TransferStatuses.Created),
        StatusFilterFor(TransferStatuses.Dispatched),
        StatusFilterFor(TransferStatuses.Completed),
        StatusFilterFor(TransferStatuses.Cancelled),
        StatusFilterFor(TransferStatuses.Returned),
    };

    private static TransferStatusFilter StatusFilterFor(string status) =>
        new(TransferStatuses.Label(status), status);

    public TransferStockViewModel(
        ITransferService transferService,
        IInventoryService inventoryService,
        IProductService productService,
        IStoreService storeService,
        IPermissionService permissions,
        ITabularExportService exporter)
    {
        _transferService = transferService;
        _inventoryService = inventoryService;
        _productService = productService;
        _storeService = storeService;
        _permissions = permissions;
        _exporter = exporter;
        _selectedStatusFilter = StatusFilters[0];

        Cart.CollectionChanged += (_, _) => RecalculateTotals();

        _searchDebounce = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(180),
        };
        _searchDebounce.Tick += async (_, _) =>
        {
            _searchDebounce.Stop();
            await SearchProductsAsync();
        };
    }

    // ═══════════════════════════════════════════════════════════════════
    // INIT
    // ═══════════════════════════════════════════════════════════════════

    [RelayCommand]
    public async Task InitAsync()
    {
        if (_initialized) { await LoadHistoryAsync(); return; }

        SetBusy(true, "Loading…");
        try
        {
            Warehouse = await _transferService.GetWarehouseAsync();
            if (Warehouse != null && !string.IsNullOrWhiteSpace(Warehouse.Name))
                WarehouseName = Warehouse.Name;

            Stores.Clear();
            foreach (var store in await _storeService.GetAllAsync())
                Stores.Add(store);
            if (Stores.Count > 0 && SelectedStore == null)
                SelectedStore = Stores[0];

            _initialized = true;
        }
        catch (Exception ex)
        {
            SetError($"Failed to load transfer data: {ex.Message}");
        }
        finally
        {
            SetBusy(false);
        }

        // Preload warehouse stock so the grid isn't empty on open.
        await SearchProductsAsync();
        await LoadHistoryAsync();
    }

    // ═══════════════════════════════════════════════════════════════════
    // PRODUCT SEARCH (warehouse stock)
    // ═══════════════════════════════════════════════════════════════════

    // Restart the debounce on every keystroke → live search without hammering the API.
    partial void OnProductSearchChanged(string value)
    {
        if (!_initialized) return;
        _searchDebounce.Stop();
        _searchDebounce.Start();
    }

    // No busy overlay here: live search must stay flicker-free. Stale responses are
    // dropped via a monotonic token so the latest keystroke always wins.
    [RelayCommand]
    public async Task SearchProductsAsync()
    {
        _searchDebounce.Stop();
        var token = ++_searchToken;
        try
        {
            var result = await _inventoryService.GetInventoryAsync(
                warehouse: true,
                search: ProductSearch,
                page: 1,
                limit: ProductSearchLimit);

            if (token != _searchToken) return; // a newer search already ran

            SearchResults.Clear();
            foreach (var item in result.Items)
                SearchResults.Add(item);

            IsSearchEmpty = SearchResults.Count == 0;
        }
        catch (Exception ex)
        {
            if (token == _searchToken) SetError($"Search failed: {ex.Message}");
        }
    }

    // Enter / scan: an exact barcode (or a single match) is added to the cart straight away;
    // several non-exact matches just stay listed so the operator picks one. Live typing never
    // auto-adds - only this command does.
    [RelayCommand]
    public async Task ScanOrSearchAsync()
    {
        var query = ProductSearch?.Trim();
        if (string.IsNullOrEmpty(query))
        {
            await SearchProductsAsync();
            return;
        }

        _searchDebounce.Stop();
        var token = ++_searchToken;   // supersedes any pending live search
        ClearError();
        try
        {
            var picked = ProductScanResolver.FindExact(SearchResults, query, i => i.Barcode)
                ?? await ProductScanResolver.FindWarehouseItemByBarcodeAsync(_productService, _inventoryService, query);

            IReadOnlyList<InventoryItem>? hits = null;
            if (picked == null)
            {
                var result = await _inventoryService.GetInventoryAsync(
                    warehouse: true, search: query, page: 1, limit: ProductSearchLimit);
                if (token != _searchToken) return;
                hits = result.Items;
                picked = ProductScanResolver.PickExactOrSingle(hits, query, i => i.Barcode);
            }
            if (token != _searchToken) return;

            if (hits != null)
            {
                SearchResults.Clear();
                foreach (var item in hits) SearchResults.Add(item);
                IsSearchEmpty = SearchResults.Count == 0;
            }

            if (picked == null)
            {
                if (hits is { Count: 0 }) SetError($"No warehouse product found for \"{query}\".");
                return;
            }

            AddToCart(picked);
            ProductSearch = string.Empty;   // ready for the next scan (live search reloads the full list)
        }
        catch (Exception ex)
        {
            if (token == _searchToken) SetError($"Search failed: {ex.Message}");
        }
    }

    [RelayCommand]
    public void AddToCart(InventoryItem? item)
    {
        item ??= SelectedSearchResult;
        if (item?.Product == null) return;

        // Already in cart → bump qty (respecting available stock).
        var existing = Cart.FirstOrDefault(c => c.ProductId == item.Product.Id);
        if (existing != null)
        {
            // Tell the operator the line already exists so a stray extra click is not silent (B-04).
            if (existing.Qty < existing.AvailableQty)
            {
                existing.Qty += 1;
                StatusMessage = $"\"{existing.ProductName}\" is already added - quantity increased to {existing.Qty}.";
            }
            else SetError($"\"{existing.ProductName}\": only {existing.AvailableQty} available in the warehouse.");
            return;
        }

        if (item.AvailableQty <= 0)
        {
            SetError($"\"{item.ProductName}\" has no available stock in the warehouse.");
            return;
        }

        var line = new TransferCartLine
        {
            ProductId      = item.Product.Id,
            ProductName    = item.ProductName,
            Barcode        = item.Barcode,
            Unit           = item.Unit,
            AvailableQty   = item.AvailableQty,
            Qty            = 1,
            PurchaseRate   = item.Pricing?.PurchaseRate ?? 0m,
            Mrp            = item.Mrp,
            RetailRate     = item.RetailRate,
            WholesaleRate  = item.WholesaleRate,
            DiscountPercent = item.Pricing?.DiscountPercent ?? 0m,
            GstPercent     = item.Product.GstPercent,
        };
        line.PropertyChanged += OnCartLineChanged;
        Cart.Add(line);
    }

    [RelayCommand]
    public void RemoveFromCart(TransferCartLine? line)
    {
        if (line == null) return;
        line.PropertyChanged -= OnCartLineChanged;
        Cart.Remove(line);
    }

    [RelayCommand]
    public void ClearCart()
    {
        foreach (var line in Cart) line.PropertyChanged -= OnCartLineChanged;
        Cart.Clear();
        Notes = string.Empty;
    }

    private void OnCartLineChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TransferCartLine.Qty))
            RecalculateTotals();
    }

    private void RecalculateTotals()
    {
        TotalQty    = Cart.Sum(c => c.Qty);
        TotalAmount = Cart.Sum(c => c.Amount);
        IsCartEmpty = Cart.Count == 0;
    }

    // ═══════════════════════════════════════════════════════════════════
    // SAVE
    // ═══════════════════════════════════════════════════════════════════

    [RelayCommand]
    public async Task SaveTransferAsync()
    {
        ClearError();

        if (Warehouse == null || string.IsNullOrEmpty(Warehouse.Id))
        {
            SetError("No warehouse configured — cannot create a transfer.");
            return;
        }
        if (SelectedStore == null)
        {
            SetError("Select a destination store.");
            return;
        }
        if (Cart.Count == 0)
        {
            SetError("Add at least one product to the transfer.");
            return;
        }

        var invalid = Cart.FirstOrDefault(c => c.Qty <= 0 || c.Qty > c.AvailableQty);
        if (invalid != null)
        {
            SetError($"\"{invalid.ProductName}\": quantity must be between 1 and {invalid.AvailableQty:0.##}.");
            return;
        }

        var request = new CreateTransferRequest
        {
            WarehouseId = Warehouse.Id,
            StoreId     = SelectedStore.Id,
            Notes       = Notes,
            Items       = Cart.Select(c => new TransferItemRequest
            {
                ProductId       = c.ProductId,
                Qty             = c.Qty,
                PurchaseRate    = c.PurchaseRate,
                Mrp             = c.Mrp,
                RetailRate      = c.RetailRate,
                WholesaleRate   = c.WholesaleRate,
                DiscountPercent = c.DiscountPercent,
                GstPercent      = c.GstPercent,
            }).ToList(),
        };

        SetBusy(true, "Saving transfer…");
        try
        {
            // Create reserves warehouse stock; dispatch + complete then move the stock
            // into the store in one shot so the saved transfer lands as "completed".
            var created = await _transferService.CreateTransferAsync(request);
            if (string.IsNullOrEmpty(created.Id))
                throw new InvalidOperationException("Server did not return a transfer id.");

            SetBusy(true, "Dispatching…");
            await _transferService.DispatchTransferAsync(created.Id);

            SetBusy(true, "Completing…");
            await _transferService.CompleteTransferAsync(created.Id);

            ResetForm();
            CurrentPage = 1;
            await LoadHistoryAsync();

            MessageBox.Show(
                $"Transfer {created.DisplayRef} completed. Stock moved from {WarehouseName} to {SelectedStore.Name}.",
                "Transfer Completed", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            // The transfer may already exist (created/dispatched) — refresh so the user
            // can finish it from the history list.
            await LoadHistoryAsync();
            SetError($"Failed to complete transfer: {ex.Message}");
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void ResetForm()
    {
        ClearCart();                 // clears cart lines + notes
        SearchResults.Clear();
        IsSearchEmpty = false;
        ProductSearch = string.Empty;
    }

    // ═══════════════════════════════════════════════════════════════════
    // HISTORY + WORKFLOW ACTIONS
    // ═══════════════════════════════════════════════════════════════════

    partial void OnSelectedStatusFilterChanged(TransferStatusFilter? value)
    {
        if (!_initialized) return;
        CurrentPage = 1;
        _ = LoadHistoryAsync();
    }

    [RelayCommand]
    public Task RefreshHistoryAsync() => LoadHistoryAsync();

    // Eye icon → fetch full transfer and open the read-only viewer.
    [RelayCommand]
    public async Task ViewTransferAsync(TransferListItem? t)
    {
        if (t == null) return;

        SetBusy(true, "Loading transfer…");
        try
        {
            var detail = await _transferService.GetTransferByIdAsync(t.Id);
            if (detail == null)
            {
                SetError("Transfer not found.");
                return;
            }

            Func<Task<bool>>? returnAction = CanReturnTransfers && detail.CanReturn
                ? () => ReturnToWarehouseAsync(detail)
                : null;
            var window = new Views.Transfers.TransferDetailWindow(detail, returnAction)
            {
                Owner = System.Windows.Application.Current.MainWindow,
            };
            SetBusy(false);   // loaded: the screen behind the window is no longer busy
            window.ShowDialog();
        }
        catch (Exception ex)
        {
            SetError($"Failed to load transfer: {ex.Message}");
        }
        finally
        {
            SetBusy(false);
        }
    }

    [RelayCommand]
    public async Task NextPageAsync()
    {
        if (!HasNextPage) return;
        CurrentPage++;
        await LoadHistoryAsync();
    }

    [RelayCommand]
    public async Task PrevPageAsync()
    {
        if (!HasPrevPage) return;
        CurrentPage--;
        await LoadHistoryAsync();
    }

    [RelayCommand]
    public Task DispatchAsync(TransferListItem? t) =>
        RunWorkflowAsync(t, "dispatch", id => _transferService.DispatchTransferAsync(id), confirm: false);

    [RelayCommand]
    public Task CompleteAsync(TransferListItem? t) =>
        RunWorkflowAsync(t, "complete", id => _transferService.CompleteTransferAsync(id), confirm: true,
            confirmText: "Complete this transfer? Warehouse stock will be deducted and added to the store.");

    [RelayCommand]
    public Task CancelAsync(TransferListItem? t) =>
        RunWorkflowAsync(t, "cancel", id => _transferService.CancelTransferAsync(id), confirm: true,
            confirmText: "Cancel this transfer? Reserved warehouse stock will be released.");

    // ── Return to warehouse (completed transfer) ──────────────────────

    /// <summary>Head-office users with the transfers update right.</summary>
    public bool CanReturnTransfers =>
        _permissions.CanUseWarehouseModule(AppModules.Transfers, PermissionAction.Update);

    /// <summary>Asks for the reason and confirms the return; null = the user backed out.</summary>
    public Func<ITransferSummary, string?> AskReturnReason { get; set; } = PromptForReturnReason;

    /// <summary>The question of the return dialog.</summary>
    public static string ReturnPrompt(ITransferSummary t) =>
        $"Return transfer {t.DisplayRef} to {t.WarehouseName}?\n" +
        $"All {t.TotalQty:0.##} pcs go back from {t.StoreName} to {t.WarehouseName}.\n\n" +
        $"Reason ({TransferReturnRules.MinReasonLength} to {TransferReturnRules.MaxReasonLength} characters):";

    private static string? PromptForReturnReason(ITransferSummary t)
    {
        var dialog = new Views.Common.TextInputDialog(
            TransferReturnRules.Title, ReturnPrompt(t), okText: "Return",
            minLength: TransferReturnRules.MinReasonLength, maxLength: TransferReturnRules.MaxReasonLength)
        {
            Owner = System.Windows.Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive),
        };
        return dialog.ShowDialog() == true ? dialog.Value : null;
    }

    /// <summary>
    /// The one way to return a transfer (history row and detail window).
    /// True when the goods are back in the warehouse.
    /// </summary>
    [RelayCommand]
    public async Task<bool> ReturnToWarehouseAsync(ITransferSummary? t)
    {
        var returned = false;
        await RunExclusiveAsync(async () => returned = await ReturnCoreAsync(t));
        return returned;
    }

    private async Task<bool> ReturnCoreAsync(ITransferSummary? t)
    {
        if (t is not { CanReturn: true } || !CanReturnTransfers) return false;

        ClearError();
        var reason = AskReturnReason(t)?.Trim();
        if (reason == null) return false;
        if (reason.Length is < TransferReturnRules.MinReasonLength or > TransferReturnRules.MaxReasonLength)
        {
            SetError($"Enter a reason of {TransferReturnRules.MinReasonLength} to {TransferReturnRules.MaxReasonLength} characters.");
            return false;
        }

        SetBusy(true, "Returning to warehouse…");
        try
        {
            await _transferService.ReturnTransferAsync(t.Id, reason);
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
            return false;
        }
        SetBusy(false);

        DialogService.Info(
            $"Transfer {t.DisplayRef} returned: {t.TotalQty:0.##} pcs are back in {t.WarehouseName}.",
            TransferReturnRules.Title);
        await LoadHistoryAsync();
        await SearchProductsAsync();   // the warehouse stock list shows the goods again
        return true;
    }

    private async Task RunWorkflowAsync(
        TransferListItem? t,
        string verb,
        Func<string, Task> action,
        bool confirm,
        string? confirmText = null)
    {
        if (t == null) return;

        if (confirm)
        {
            var ok = MessageBox.Show(
                confirmText ?? $"Are you sure you want to {verb} this transfer?",
                "Confirm", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (ok != MessageBoxResult.Yes) return;
        }

        SetBusy(true, $"Processing {verb}…");
        try
        {
            await action(t.Id);
            await LoadHistoryAsync();
        }
        catch (Exception ex)
        {
            SetError($"Failed to {verb} transfer: {ex.Message}");
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task LoadHistoryAsync()
    {
        SetBusy(true, "Loading transfers…");
        try
        {
            var result = await _transferService.GetTransfersAsync(
                status: SelectedStatusFilter?.Value,
                page: CurrentPage,
                limit: HistoryPageSize);

            Transfers.Clear();
            foreach (var t in result.Items) Transfers.Add(t);

            TotalCount     = result.TotalCount;
            TotalPages     = Math.Max(1, result.TotalPages);
            HasNextPage    = CurrentPage < TotalPages;
            HasPrevPage    = CurrentPage > 1;
            IsHistoryEmpty = Transfers.Count == 0;
        }
        catch (Exception ex)
        {
            SetError($"Failed to load transfers: {ex.Message}");
            IsHistoryEmpty = Transfers.Count == 0;
        }
        finally
        {
            SetBusy(false);
        }
    }

    // ── Export (Excel / PDF) ───────────────────────────────────────────
    private string? _exportStatus;

    public bool CanExport => _permissions.CanExport(AppModules.Transfers);

    public string ExportTitle => "Stock Transfers";

    public IReadOnlyList<ExportColumn> ExportColumns { get; } = ExportColumnBuilder.For<TransferListItem>()
        .Text("Transfer #", r => r.DisplayRef)
        .DateTime("Date", r => r.CreatedAt)
        .Text("From", r => r.WarehouseName)
        .Text("To Store", r => r.StoreName)
        .Decimal("Total Qty", r => r.TotalQty, ExportTotal.Sum)
        .Currency("Total Amount", r => r.TotalAmount, ExportTotal.Sum)
        .Text("Status", r => r.StatusLabel)
        .Text("Notes", r => r.Notes)
        .Build();

    public IReadOnlyList<(string, string)> ExportFilterSummary()
    {
        var summary = new List<(string, string)>();
        if (!string.IsNullOrWhiteSpace(_exportStatus)) summary.Add(("Status", _exportStatus));
        return summary;
    }

    public void BeginExport()
    {
        _exportStatus = SelectedStatusFilter?.Value;
    }

    public async Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        var result = await _transferService.GetTransfersAsync(
            status: _exportStatus,
            page: page,
            limit: pageSize);
        return new ExportPage(result.Items.Cast<object>().ToList(), result.TotalCount);
    }

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}

// One editable line in the new-transfer cart.
public partial class TransferCartLine : ObservableObject
{
    public string ProductId { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string Barcode { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public decimal AvailableQty { get; set; }
    public decimal PurchaseRate { get; set; }
    public decimal Mrp { get; set; }
    public decimal RetailRate { get; set; }
    public decimal WholesaleRate { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal GstPercent { get; set; }

    [ObservableProperty] private decimal _qty = 1;

    public decimal Amount => Qty * PurchaseRate;

    partial void OnQtyChanged(decimal value) => OnPropertyChanged(nameof(Amount));
}

// History status filter shown in the header combo.
public class TransferStatusFilter
{
    public string Label { get; }
    public string? Value { get; }

    public TransferStatusFilter(string label, string? value)
    {
        Label = label;
        Value = value;
    }

    public override string ToString() => Label;
}
