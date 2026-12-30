using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Helpers.BillDetail;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;

namespace POS.Client.ViewModels;

// ── Returned line (inventory IN, refund value) ───────────────────────────────
public partial class SaleReturnLine : ObservableObject
{
    public int     No           { get; set; }
    public string  ProductId    { get; set; } = string.Empty;
    public string  ProductName  { get; set; } = string.Empty;
    public string  Unit         { get; set; } = string.Empty;
    public decimal SoldQty      { get; set; }
    public decimal ReturnedQty  { get; set; }
    public decimal RemainingQty { get; set; }
    public decimal PerUnitTotal { get; set; }   // GST-inclusive per-unit value
    public decimal Rate         { get; set; }   // pre-GST selling rate
    public decimal GstPercent   { get; set; }
    public decimal Mrp          { get; set; }

    [ObservableProperty] private decimal _returnQty;
    [ObservableProperty] private decimal _returnAmount;

    public event Action? Changed;

    partial void OnReturnQtyChanged(decimal value)
    {
        if (value < 0)            { ReturnQty = 0;            return; }
        if (value > RemainingQty) { ReturnQty = RemainingQty; return; }
        ReturnAmount = Math.Round(PerUnitTotal * ReturnQty, 2);
        Changed?.Invoke();
    }
}

// ── Exchange line (inventory OUT, new sale value) ────────────────────────────
public partial class SaleReturnExchangeLine : ObservableObject
{
    public int    No          { get; set; }
    public string ProductId   { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string Unit        { get; set; } = string.Empty;
    public decimal AvailableQty { get; set; }
    public decimal Mrp         { get; set; }

    [ObservableProperty] private decimal _qty = 1;
    [ObservableProperty] private decimal _rate;            // pre-GST selling rate
    [ObservableProperty] private decimal _retailRate;
    [ObservableProperty] private decimal _gstPercent;
    [ObservableProperty] private decimal _discountPercent;
    [ObservableProperty] private decimal _amount;          // GST-incl line total

    public event Action? Changed;

    partial void OnQtyChanged(decimal value)             => Recalc();
    partial void OnRateChanged(decimal value)            => Recalc();
    partial void OnGstPercentChanged(decimal value)      => Recalc();
    partial void OnDiscountPercentChanged(decimal value) => Recalc();

    private void Recalc()
    {
        decimal eff = Rate * (1m - DiscountPercent / 100m);
        Amount = Math.Round(eff * (1m + GstPercent / 100m) * Qty, 2);
        Changed?.Invoke();
    }
}

// ── SaleReturnModuleViewModel ─────────────────────────────────────────────────
/// <summary>A super-admin store/warehouse scope target for the eligible-sales search.</summary>
public sealed class ReturnScopeOption
{
    public string  Label       { get; init; } = string.Empty;
    public string? SaleType    { get; init; }   // retail | wholesale | null(=all)
    public string? StoreId     { get; init; }
    public string? WarehouseId { get; init; }
}

public partial class SaleReturnModuleViewModel : BaseViewModel, IExportableList
{
    private readonly ISalesService       _salesService;
    private readonly IProductService     _productService;
    private readonly IAuthService        _authService;
    private readonly IStoreService       _storeService;
    private readonly IWarehouseService   _warehouseService;
    private readonly ICashSessionService _cashSessionService;
    private readonly IPermissionService  _permissions;
    private readonly ITabularExportService _exporter;
    private readonly IFirmSelectionStore _firmSelection;
    private readonly IBillingLookupCache _lookupCache;

    // Armed once the initial scope is picked: later scope changes are the user's
    // choice and are remembered per device (super admin only).
    private bool _firmMemoryReady;

    // Daily cash-session gate — a store may only raise a Sale Return when it has
    // a cash session opened *today* (IST). See CashSessionGate. Warehouse-scoped
    // returns are exempt (no cash drawer).
    private bool _cashSessionGateOk;
    private bool _cashSessionGateInitialized;

    // ── Live clock ────────────────────────────────────────────────────────────
    [ObservableProperty] private string _currentDateTime = POS.Client.Helpers.IstDateTime.Now.ToString("dd-MMM-yyyy  hh:mm:ss tt");

    // ── Sale reference search ───────────────────────────────────────────────────
    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private bool   _isSearchDropdownOpen;
    [ObservableProperty] private bool   _isSearching;
    public ObservableCollection<EligibleSale> SearchResults { get; } = new();

    // ── Store-wise scope (super admin filters; store users are server-locked) ────
    [ObservableProperty] private bool   _isSuperAdmin;
    [ObservableProperty] private bool   _isStoreScoped;
    [ObservableProperty] private string _scopeStoreName = string.Empty;
    [ObservableProperty] private ReturnScopeOption? _selectedScope;
    public ObservableCollection<ReturnScopeOption> ScopeOptions { get; } = new();
    private bool _scopeLoaded;

    // ── Loaded sale header ──────────────────────────────────────────────────────
    [ObservableProperty] private bool    _isSaleLoaded;
    [ObservableProperty] private string  _originalSaleId   = string.Empty;
    [ObservableProperty] private string  _originalBillNo   = string.Empty;
    [ObservableProperty] private string  _originalBillDate = string.Empty;
    [ObservableProperty] private string  _customerName     = string.Empty;
    [ObservableProperty] private string  _customerMobile   = string.Empty;
    [ObservableProperty] private string  _customerGstin    = string.Empty;
    [ObservableProperty] private string  _customerAddress  = string.Empty;
    [ObservableProperty] private decimal _originalTotal;
    [ObservableProperty] private string  _saleType = string.Empty;
    private bool _hasCustomer;

    // ── Mode + config ───────────────────────────────────────────────────────────
    [ObservableProperty] private string   _mode             = "refund";   // refund | exchange
    [ObservableProperty] private bool      _isExchangeMode;
    [ObservableProperty] private string    _returnType       = "invoice";
    [ObservableProperty] private DateTime  _returnDate       = POS.Client.Helpers.IstDateTime.Instant;
    [ObservableProperty] private string    _reason           = string.Empty;
    [ObservableProperty] private string    _reasonCode       = "other";
    [ObservableProperty] private string    _damageDisposition = "restock";
    [ObservableProperty] private string    _referenceNumber  = string.Empty;

    // ── Settlement ──────────────────────────────────────────────────────────────
    // Cash / bank + exact account are chosen at save time in the Payment / Refund
    // dialog; these hold the resolved values for the payload + history display.
    [ObservableProperty] private string  _settlementType  = "cash";
    [ObservableProperty] private string  _refundMode      = "cash";
    [ObservableProperty] private string  _settlementNotes = string.Empty;

    // ── Overall discounts ───────────────────────────────────────────────────────
    [ObservableProperty] private decimal _overallDiscountPercent;
    [ObservableProperty] private decimal _overallDiscountAmount;
    [ObservableProperty] private decimal _exOverallDiscountPercent;
    [ObservableProperty] private decimal _exOverallDiscountAmount;
    private bool _syncDisc, _syncExDisc;

    // ── Computed totals ─────────────────────────────────────────────────────────
    [ObservableProperty] private decimal _returnTotalQty;
    [ObservableProperty] private decimal _returnTaxable;
    [ObservableProperty] private decimal _returnGst;
    [ObservableProperty] private decimal _returnFinal;
    [ObservableProperty] private decimal _exchangeTotalQty;
    [ObservableProperty] private decimal _exchangeFinal;
    [ObservableProperty] private decimal _priceDifference;

    // ── Derived engine state (read-only display) ───────────────────────────────
    [ObservableProperty] private string  _computedReturnMode = "refund";
    [ObservableProperty] private string  _computedDirection  = "refund_to_customer";
    [ObservableProperty] private decimal _settlementAmount;
    [ObservableProperty] private string  _settlementSummary  = string.Empty;

    // ── Exchange product search ─────────────────────────────────────────────────
    [ObservableProperty] private string _exchangeSearch = string.Empty;
    [ObservableProperty] private bool   _isExchangeDropdownOpen;
    public ObservableCollection<Product> ExchangeSearchResults { get; } = new();

    // ── Grids ───────────────────────────────────────────────────────────────────
    public ObservableCollection<SaleReturnLine>         ReturnLines   { get; } = new();
    public ObservableCollection<SaleReturnExchangeLine> ExchangeLines { get; } = new();
    [ObservableProperty] private SaleReturnLine?         _selectedLine;
    [ObservableProperty] private SaleReturnExchangeLine? _selectedExchangeLine;

    // ── Right panel ─────────────────────────────────────────────────────────────
    [ObservableProperty] private bool    _isPastReturnsPanelVisible = true;
    [ObservableProperty] private bool    _isTodayLoading;
    [ObservableProperty] private int     _todayCount;
    [ObservableProperty] private decimal _todayTotal;
    [ObservableProperty] private string  _filterRef    = string.Empty;
    [ObservableProperty] private string  _filterText   = string.Empty;
    private readonly List<SaleReturnListItem> _allToday = new();
    public ObservableCollection<SaleReturnListItem> TodayReturns { get; } = new();

    // ── Option lists ────────────────────────────────────────────────────────────
    public List<string> ReturnTypes        { get; } = ["invoice", "estimate"];
    public List<string> ReasonCodes         { get; } = ["damaged", "size_issue", "manufacturing_defect", "wrong_product", "other"];
    public List<string> DamageDispositions  { get; } = ["restock", "damage_stock", "dead_stock", "supplier_return"];

    private bool _isLoading;
    private CancellationTokenSource? _saleSearchCts;
    private CancellationTokenSource? _exchangeSearchCts;

    // ── Events for view layer ───────────────────────────────────────────────────
    public event Action? FocusSearchRequested;
    public event Action? FocusExchangeRequested;
    public event Action<SaleReturnPrintData, bool>? PrintRequested;
    public event Action<SaleReturnDetail>? ViewReturnRequested;
    /// <summary>Ask the view to open the Payment &amp; Save dialog to collect the exchange difference. Returns null if cancelled.</summary>
    public event Func<decimal, string?, PaymentSplitResult?>? CollectDialogRequested;
    /// <summary>Ask the view to open the refund-account dialog. Returns null if cancelled.</summary>
    public event Func<decimal, string?, RefundAccountResult?>? RefundDialogRequested;
    /// <summary>Ask the view for the customer an unpaid exchange difference is held against. Null if cancelled.</summary>
    public event Func<CustomerCaptureRequest, CustomerCaptureResult?>? CustomerCaptureRequested;
    /// <summary>
    /// Raised when the scoped store cannot raise a return yet — no cash session
    /// opened today, or a stale prior-day session still open. The view warns and
    /// navigates away (the screen never opens).
    /// </summary>
    public event Action<string>? CashSessionGateBlocked;

    public SaleReturnModuleViewModel(
        ISalesService salesService,
        IProductService productService,
        IAuthService authService,
        IStoreService storeService,
        IWarehouseService warehouseService,
        ICashSessionService cashSessionService,
        IPermissionService permissions,
        ITabularExportService exporter,
        IFirmSelectionStore firmSelection,
        IBillingLookupCache lookupCache)
    {
        _salesService       = salesService;
        _productService     = productService;
        _authService        = authService;
        _storeService       = storeService;
        _warehouseService   = warehouseService;
        _cashSessionService = cashSessionService;
        _permissions        = permissions;
        _exporter           = exporter;
        _firmSelection      = firmSelection;
        _lookupCache        = lookupCache;

        var clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        clock.Tick += (_, _) =>
        {
            CurrentDateTime = POS.Client.Helpers.IstDateTime.Now.ToString("dd-MMM-yyyy  hh:mm:ss tt");
            ReturnDate = POS.Client.Helpers.IstDateTime.Instant;
        };
        clock.Start();
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // INIT
    // ═══════════════════════════════════════════════════════════════════════════
    [RelayCommand]
    public async Task InitAsync()
    {
        ResetForm();
        IsPastReturnsPanelVisible = true;
        await LoadScopeAsync();

        // Daily cash-session gate — bounce out before the screen is usable when
        // the scoped store has no session opened today (or a stale one still open).
        if (!await EnforceCashSessionGateAsync()) return;

        await LoadTodayAsync();
        FocusSearchRequested?.Invoke();
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // DAILY CASH-SESSION GATE
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Checks the scoped store's active cash session against the daily gate.
    /// Returns true when a return is allowed. Warehouse-scoped returns are exempt.
    /// A transport error is not treated as a block (must not brick on a network
    /// blip) but leaves the gate un-satisfied so save re-checks.
    /// </summary>
    private async Task<bool> EnforceCashSessionGateAsync()
    {
        _cashSessionGateOk = false;
        _cashSessionGateInitialized = true;

        // Warehouse (wholesale) scope has no cash drawer — nothing to gate.
        if (IsSuperAdmin && SelectedScope != null
            && string.IsNullOrEmpty(SelectedScope.StoreId)
            && !string.IsNullOrEmpty(SelectedScope.WarehouseId))
        {
            _cashSessionGateOk = true;
            return true;
        }

        var storeId = ScopedStoreId;
        if (string.IsNullOrEmpty(storeId))
        {
            // No concrete store yet (super admin before scope resolves) — don't
            // hard-block; the save backstop re-checks once a store is chosen.
            _cashSessionGateOk = true;
            return true;
        }

        CashSession? active;
        try
        {
            active = await _cashSessionService.GetActiveAsync(storeId);
        }
        catch
        {
            _cashSessionGateOk = true;
            return true;
        }

        var result = CashSessionGate.Evaluate(active, ResolveScopeName(), "Sale Return");
        _cashSessionGateOk = result.Allowed;
        if (!result.Allowed) CashSessionGateBlocked?.Invoke(result.Message);
        return result.Allowed;
    }

    /// <summary>
    /// Resolve the store-wise scope. Super admins get an "All + per-store + warehouse"
    /// picker that filters eligible bills; store-scoped users are locked to their own
    /// store by the server, so they only see a store badge.
    /// </summary>
    private async Task LoadScopeAsync()
    {
        if (_scopeLoaded) return;
        var user = _authService.CurrentUser;
        IsSuperAdmin  = user != null && string.Equals(user.Role, "super_admin", StringComparison.OrdinalIgnoreCase);
        IsStoreScoped = !IsSuperAdmin;

        if (IsSuperAdmin)
        {
            // No "All" — every sale return must be bound to exactly one store/warehouse.
            // Firm list + warehouse go through the offline billing cache (4 s live budget).
            ScopeOptions.Clear();
            DateTime? cachedAtUtc = null;
            bool fromCache = false;
            try
            {
                var stores = await _lookupCache.GetStoresAsync();
                if (stores.FromCache) { fromCache = true; cachedAtUtc = stores.CachedAtUtc; }
                foreach (var s in stores.Value.Where(s => !string.IsNullOrEmpty(s.Id)))
                    ScopeOptions.Add(new ReturnScopeOption { Label = $"🏪 {s.Name} (Retail)", SaleType = "retail", StoreId = s.Id });

                var wh = await _lookupCache.GetWarehouseAsync();
                if (wh.FromCache) { fromCache = true; cachedAtUtc ??= wh.CachedAtUtc; }
                if (wh.Value != null && !string.IsNullOrEmpty(wh.Value.Id))
                    ScopeOptions.Add(new ReturnScopeOption { Label = $"🏬 {wh.Value.Name} (Wholesale)", SaleType = "wholesale", WarehouseId = wh.Value.Id });
            }
            catch { /* leaves the picker empty — search stays blocked until it loads */ }
            SelectedScope = await PickRememberedScopeAsync() ?? ScopeOptions.FirstOrDefault();
            _firmMemoryReady = true;
            if (fromCache) StatusMessage = BillingCachePolicy.OfflineFirmListStatus(cachedAtUtc);
        }
        else
        {
            ScopeStoreName = user?.StoreName ?? user?.FirmName ?? "My Store";
        }
        _scopeLoaded = true;
    }

    /// <summary>Filter args for the eligible-sales query. Empty for store-scoped users (server locks).</summary>
    private (string? saleType, string? storeId, string? warehouseId) ScopeFilter()
        => (!IsSuperAdmin || SelectedScope == null)
            ? (null, null, null)
            : (SelectedScope.SaleType, SelectedScope.StoreId, SelectedScope.WarehouseId);

    /// <summary>True once a concrete location is chosen. Store users are always ready (server-locked).</summary>
    private bool ScopeReady =>
        !IsSuperAdmin ||
        (SelectedScope != null && (!string.IsNullOrEmpty(SelectedScope.StoreId) || !string.IsNullOrEmpty(SelectedScope.WarehouseId)));

    /// <summary>The store id the return is scoped to — for store-scoped product/stock lookups. Null for warehouse scope.</summary>
    private string? ScopedStoreId =>
        IsSuperAdmin ? SelectedScope?.StoreId : _authService.CurrentUser?.StoreId;

    /// <summary>Firm memory key of a scope option: <c>store:&lt;id&gt;</c> or <c>warehouse:&lt;id&gt;</c>.</summary>
    private static string ScopeOptionKey(ReturnScopeOption o) =>
        !string.IsNullOrEmpty(o.StoreId) ? FirmOptionKeys.Store(o.StoreId) : FirmOptionKeys.Warehouse(o.WarehouseId);

    /// <summary>
    /// The scope this super admin last used on this device — only while it is still listed
    /// and (for a store) its cash session allows a return today, so the screen never opens
    /// blocked on a remembered store. Offline (gate unreachable) keeps the memory; the
    /// warehouse scope is exempt from the gate.
    /// </summary>
    private async Task<ReturnScopeOption?> PickRememberedScopeAsync()
    {
        var remembered = FirmSelectionResolver.Resolve<ReturnScopeOption>(
            ScopeOptions, ScopeOptionKey, _firmSelection.GetLast(FirmSelectionScreens.SaleReturn), null);
        if (remembered == null || string.IsNullOrEmpty(remembered.StoreId)) return remembered;
        try
        {
            var active = await _cashSessionService.GetActiveAsync(remembered.StoreId);
            var name = remembered.Label.Replace("🏪", string.Empty).Trim();
            return CashSessionGate.Evaluate(active, name, "Sale Return").Allowed ? remembered : null;
        }
        catch
        {
            return remembered;
        }
    }

    /// <summary>Header "Firm:" text — the scoped store / warehouse, else the business name.</summary>
    public string ScopeDisplayName
    {
        get
        {
            var name = ResolveScopeName();
            return string.IsNullOrWhiteSpace(name) ? (_authService.CurrentUser?.FirmName ?? string.Empty) : name;
        }
    }

    partial void OnScopeStoreNameChanged(string value) => OnPropertyChanged(nameof(ScopeDisplayName));

    partial void OnSelectedScopeChanged(ReturnScopeOption? value)
    {
        OnPropertyChanged(nameof(ScopeDisplayName));

        // A super admin's own scope change is remembered for this device + user.
        if (_firmMemoryReady && IsSuperAdmin && value != null)
            _firmSelection.Remember(FirmSelectionScreens.SaleReturn, ScopeOptionKey(value));

        // Re-check the daily cash-session gate for the newly picked store.
        if (_cashSessionGateInitialized) _ = EnforceCashSessionGateAsync();

        // Re-run the live search under the new scope when a query is present.
        if (string.IsNullOrWhiteSpace(SearchQuery)) { SearchResults.Clear(); IsSearchDropdownOpen = false; return; }
        _saleSearchCts?.Cancel();
        _saleSearchCts = new CancellationTokenSource();
        _ = LiveSaleSearchAsync(SearchQuery.Trim(), _saleSearchCts.Token);
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // SALE SEARCH
    // ═══════════════════════════════════════════════════════════════════════════
    partial void OnSearchQueryChanged(string value)
    {
        _saleSearchCts?.Cancel();
        if (value.Trim().Length < 1) { SearchResults.Clear(); IsSearchDropdownOpen = false; return; }
        if (!ScopeReady) { StatusMessage = "Select a store or warehouse first."; return; }
        _saleSearchCts = new CancellationTokenSource();
        _ = LiveSaleSearchAsync(value.Trim(), _saleSearchCts.Token);
    }

    private async Task LiveSaleSearchAsync(string query, CancellationToken ct)
    {
        try
        {
            await Task.Delay(70, ct);
            var (saleType, storeId, warehouseId) = ScopeFilter();
            var results = await _salesService.GetEligibleSalesListAsync(query, saleType, 15, storeId, warehouseId);
            if (ct.IsCancellationRequested) return;
            SearchResults.Clear();
            foreach (var r in results) SearchResults.Add(r);
            IsSearchDropdownOpen = SearchResults.Count > 0;
        }
        catch (OperationCanceledException) { }
        catch { }
    }

    [RelayCommand]
    public async Task SearchAsync()
    {
        if (!ScopeReady) { SetError("Select a store or warehouse before searching bills."); return; }
        IsSearching = true;
        try
        {
            var (saleType, storeId, warehouseId) = ScopeFilter();
            var results = await _salesService.GetEligibleSalesListAsync(SearchQuery.Trim(), saleType, 20, storeId, warehouseId);
            SearchResults.Clear();
            foreach (var r in results) SearchResults.Add(r);
            IsSearchDropdownOpen = SearchResults.Count > 0;
            if (SearchResults.Count == 0) StatusMessage = "No returnable bills found.";
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { IsSearching = false; }
    }

    [RelayCommand]
    public async Task SelectSaleAsync(EligibleSale? sale)
    {
        if (sale == null || string.IsNullOrEmpty(sale.Id)) return;
        IsSearchDropdownOpen = false;
        SearchResults.Clear();
        SearchQuery = string.Empty;
        await LoadSaleAsync(sale.Id);
    }

    [RelayCommand]
    public async Task LoadSaleAsync(string saleId)
    {
        if (string.IsNullOrEmpty(saleId)) return;
        if (!ScopeReady) { SetError("Select a store or warehouse first."); return; }
        SetBusy(true, "Loading sale…");
        try
        {
            var sale = await _salesService.GetSaleForReturnAsync(
                saleId, SelectedScope?.StoreId, SelectedScope?.WarehouseId);
            if (sale == null) { SetError("Sale not found."); return; }
            if (string.Equals(sale.Status, "cancelled", StringComparison.OrdinalIgnoreCase))
            { SetError("This sale is cancelled and cannot be returned."); return; }

            ResetForm();

            OriginalSaleId   = sale.Id;
            OriginalBillNo   = sale.BillNo;
            OriginalBillDate = sale.BillDate.ToString("dd/MM/yyyy");
            CustomerName     = sale.Customer?.Name    ?? "Walk-in";
            CustomerMobile   = sale.Customer?.Mobile  ?? string.Empty;
            CustomerGstin    = sale.Customer?.Gstin   ?? string.Empty;
            CustomerAddress  = sale.Customer?.Address ?? string.Empty;
            OriginalTotal    = sale.GrandTotal;
            SaleType         = sale.IsOnline ? "Online" : (sale.IsWholesale ? "Wholesale" : "Retail");
            _hasCustomer     = !string.IsNullOrWhiteSpace(CustomerMobile) &&
                               !string.Equals(CustomerName, "Walk-in", StringComparison.OrdinalIgnoreCase);
            IsSaleLoaded     = true;

            _isLoading = true;
            int no = 1;
            foreach (var it in sale.Items)
            {
                if (it.RemainingQty <= 0) continue;
                var perUnit = it.Qty > 0 ? Math.Round(it.TotalAmount / it.Qty, 4) : 0;
                var row = new SaleReturnLine
                {
                    No           = no++,
                    ProductId    = it.ProductInfo?.Id   ?? string.Empty,
                    ProductName  = it.ProductInfo?.Name ?? string.Empty,
                    Unit         = it.ProductInfo?.Unit ?? string.Empty,
                    SoldQty      = it.Qty,
                    ReturnedQty  = it.ReturnedQty,
                    RemainingQty = it.RemainingQty,
                    PerUnitTotal = perUnit,
                    Rate         = it.Rate,
                    GstPercent   = it.GstPercent,
                    Mrp          = it.Mrp,
                };
                row.Changed += RecalculateAll;
                ReturnLines.Add(row);
            }
            _isLoading = false;

            if (ReturnLines.Count == 0)
            {
                SetError("All items in this bill have already been returned.");
                IsSaleLoaded = false;
                return;
            }

            RecalculateAll();
            StatusMessage = $"Loaded bill #{OriginalBillNo}. Enter return quantities.";
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { if (IsBusy) SetBusy(false, string.Empty); }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // MODE
    // ═══════════════════════════════════════════════════════════════════════════
    partial void OnModeChanged(string value)
    {
        IsExchangeMode = value == "exchange";
        RecalculateAll();
    }

    [RelayCommand]
    public void SetRefundMode() => Mode = "refund";

    [RelayCommand]
    public void SetExchangeMode() => Mode = "exchange";

    /// <summary>F4 — flip refund ⇄ exchange.</summary>
    [RelayCommand]
    public void ToggleMode() => Mode = Mode == "refund" ? "exchange" : "refund";

    /// <summary>F6 — jump back to the bill search box (clears the loaded bill).</summary>
    [RelayCommand]
    public void FocusBillSearch()
    {
        if (IsSaleLoaded) ResetForm();
        FocusSearchRequested?.Invoke();
    }

    /// <summary>F10 — focus the exchange product search (switches to exchange mode first).</summary>
    [RelayCommand]
    public void FocusExchangeSearch()
    {
        if (!IsSaleLoaded) return;
        if (!IsExchangeMode) Mode = "exchange";
        FocusExchangeRequested?.Invoke();
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // RETURN LINES
    // ═══════════════════════════════════════════════════════════════════════════
    [RelayCommand]
    public void SelectAll()
    {
        foreach (var l in ReturnLines) l.ReturnQty = l.RemainingQty;
        RecalculateAll();
    }

    [RelayCommand]
    public void ClearAll()
    {
        foreach (var l in ReturnLines) l.ReturnQty = 0;
        RecalculateAll();
    }

    [RelayCommand]
    public void RemoveLine(SaleReturnLine? line)
    {
        if (line == null) return;
        ReturnLines.Remove(line);
        int n = 1; foreach (var l in ReturnLines) l.No = n++;
        RecalculateAll();
    }

    [RelayCommand]
    public void RemoveSelectedLine() { if (SelectedLine != null) RemoveLine(SelectedLine); }

    // ═══════════════════════════════════════════════════════════════════════════
    // EXCHANGE LINES
    // ═══════════════════════════════════════════════════════════════════════════
    partial void OnExchangeSearchChanged(string value)
    {
        _exchangeSearchCts?.Cancel();
        if (value.Trim().Length < 2) { ExchangeSearchResults.Clear(); IsExchangeDropdownOpen = false; return; }
        _exchangeSearchCts = new CancellationTokenSource();
        _ = LiveExchangeSearchAsync(value.Trim(), _exchangeSearchCts.Token);
    }

    // Store-scoped exchange stock — productId → available qty at the scoped store.
    private readonly Dictionary<string, decimal> _storeAvail = new();

    private async Task LiveExchangeSearchAsync(string query, CancellationToken ct)
    {
        try
        {
            await Task.Delay(90, ct);
            var candidates = await FetchExchangeCandidatesAsync(query, ct);
            if (ct.IsCancellationRequested) return;
            ShowExchangeCandidates(candidates);
        }
        catch (OperationCanceledException) { }
        catch { }
    }

    // Search products for the exchange grid: store scope → that store's stock only (with live qty),
    // warehouse scope → global product search. Returns the rows plus their store availability.
    private async Task<ExchangeCandidates> FetchExchangeCandidatesAsync(string query, CancellationToken ct)
    {
        var storeId = ScopedStoreId;
        if (!string.IsNullOrEmpty(storeId))
        {
            var lookups = await _productService.SearchInStoreAsync(storeId, query, 15, ct);
            var rows = new List<Product>();
            var avail = new Dictionary<string, decimal>();
            foreach (var l in lookups) AppendStoreLookup(l, rows, avail);
            return new ExchangeCandidates(rows, avail);
        }

        var results = await _productService.SearchAsync(query);
        return new ExchangeCandidates(results, new Dictionary<string, decimal>());
    }

    // Exact barcode lookup for the exchange grid: store-scoped inventory endpoint in store scope
    // (keeps live qty), the business-wide exact endpoint in warehouse scope.
    private async Task<ExchangeCandidates?> FetchExactExchangeAsync(string query)
    {
        var storeId = ScopedStoreId;
        if (!string.IsNullOrEmpty(storeId))
        {
            StoreProductLookup? lookup;
            try { lookup = await _productService.GetFromStoreByBarcodeAsync(storeId, query); }
            catch (System.Net.Http.HttpRequestException) { return null; }   // not stocked in this store → fall back to search
            if (lookup == null) return null;
            var rows = new List<Product>();
            var avail = new Dictionary<string, decimal>();
            AppendStoreLookup(lookup, rows, avail);
            return rows.Count == 0 ? null : new ExchangeCandidates(rows, avail);
        }

        var product = await _productService.GetByBarcodeAsync(query);
        return product == null ? null : new ExchangeCandidates(new List<Product> { product }, new Dictionary<string, decimal>());
    }

    // Maps a store inventory row to an exchange Product (Barcode included so a re-scan matches).
    private static void AppendStoreLookup(StoreProductLookup l, List<Product> rows, Dictionary<string, decimal> avail)
    {
        if (l.Product == null || string.IsNullOrEmpty(l.Product.Id)) return;
        avail[l.Product.Id] = l.AvailableQty;
        rows.Add(new Product
        {
            Id            = l.Product.Id,
            Name          = l.Product.Name,
            Barcode       = l.Product.Barcode,
            Unit          = l.Product.Unit,
            GstPercent    = l.Product.GstPercent,
            Stock         = (int)Math.Floor(l.AvailableQty),
            Mrp           = l.Pricing?.Mrp ?? 0,
            RetailRate    = l.Pricing?.RetailRate ?? 0,
            WholesaleRate = l.Pricing?.WholesaleRate ?? 0,
        });
    }

    private void ShowExchangeCandidates(ExchangeCandidates candidates)
    {
        ExchangeSearchResults.Clear();
        _storeAvail.Clear();
        foreach (var kv in candidates.Availability) _storeAvail[kv.Key] = kv.Value;
        foreach (var r in candidates.Products) ExchangeSearchResults.Add(r);
        IsExchangeDropdownOpen = ExchangeSearchResults.Count > 0;
    }

    private sealed record ExchangeCandidates(List<Product> Products, Dictionary<string, decimal> Availability);

    /// <summary>
    /// Enter / scan in the exchange box: an exact barcode (or a single match) is added on the FIRST
    /// Enter; several non-exact matches open the dropdown, and Enter on an open dropdown takes the
    /// exact hit if listed, else the top row.
    /// </summary>
    [RelayCommand]
    public async Task ScanExchangeAsync()
    {
        var query = ExchangeSearch?.Trim();
        if (string.IsNullOrEmpty(query)) return;

        _exchangeSearchCts?.Cancel();   // Enter supersedes the pending live search
        var cts = new CancellationTokenSource();
        _exchangeSearchCts = cts;

        try
        {
            var wasOpen = IsExchangeDropdownOpen && ExchangeSearchResults.Count > 0;
            var pick = ProductScanResolver.FindExact(ExchangeSearchResults, query, p => p.Barcode);

            if (pick == null)
            {
                var exact = await FetchExactExchangeAsync(query);
                if (cts.IsCancellationRequested) return;
                if (exact != null)
                {
                    ShowExchangeCandidates(exact);
                    pick = exact.Products[0];
                }
            }

            if (pick == null)
            {
                var candidates = wasOpen
                    ? new ExchangeCandidates(ExchangeSearchResults.ToList(), new Dictionary<string, decimal>(_storeAvail))
                    : await FetchExchangeCandidatesAsync(query, cts.Token);
                if (cts.IsCancellationRequested) return;

                pick = ProductScanResolver.PickExactOrSingle(candidates.Products, query, p => p.Barcode);
                if (pick == null && candidates.Products.Count > 1)
                {
                    if (!wasOpen) { ShowExchangeCandidates(candidates); return; }
                    pick = candidates.Products[0];
                }
                if (pick == null)
                {
                    SetError($"No product found for \"{query}\".");
                    return;
                }
                if (!wasOpen) ShowExchangeCandidates(candidates);
            }

            AddExchangeProduct(pick);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { SetError(ex.Message); }
    }

    [RelayCommand]
    public void AddExchangeProduct(Product? product)
    {
        if (product == null) return;
        IsExchangeDropdownOpen = false;
        ExchangeSearchResults.Clear();
        ExchangeSearch = string.Empty;

        var existing = ExchangeLines.FirstOrDefault(l => l.ProductId == product.Id.ToString());
        if (existing != null) { existing.Qty += 1; RecalculateAll(); return; }

        decimal rate = IsWholesaleRate(product) ? product.WholesaleRate : product.RetailRate;
        decimal avail = _storeAvail.TryGetValue(product.Id.ToString(), out var q) ? q : product.Stock;
        var line = new SaleReturnExchangeLine
        {
            No           = ExchangeLines.Count + 1,
            ProductId    = product.Id.ToString(),
            ProductName  = product.Name,
            Unit         = product.Unit,
            AvailableQty = avail,
            Mrp          = product.Mrp,
            GstPercent   = product.GstPercent,
            RetailRate   = product.RetailRate,
        };
        line.Rate = rate > 0 ? rate : product.TaxableRate;   // triggers Recalc
        line.Changed += RecalculateAll;
        ExchangeLines.Add(line);
        RecalculateAll();
    }

    // Wholesale + online sales price exchange items at wholesale rate (mirrors web client).
    private bool IsWholesaleRate(Product _) =>
        string.Equals(SaleType, "Wholesale", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(SaleType, "Online", StringComparison.OrdinalIgnoreCase);

    [RelayCommand]
    public void RemoveExchangeLine(SaleReturnExchangeLine? line)
    {
        if (line == null) return;
        ExchangeLines.Remove(line);
        int n = 1; foreach (var l in ExchangeLines) l.No = n++;
        RecalculateAll();
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // OVERALL DISCOUNT SYNC
    // ═══════════════════════════════════════════════════════════════════════════
    partial void OnOverallDiscountPercentChanged(decimal value)
    {
        if (_syncDisc || _isLoading) return;
        _syncDisc = true;
        decimal sub = ReturnLines.Sum(l => l.ReturnAmount);
        OverallDiscountAmount = sub > 0 ? Math.Round(sub * value / 100m, 2) : 0;
        _syncDisc = false;
        RecalculateAll();
    }

    partial void OnOverallDiscountAmountChanged(decimal value)
    {
        if (_syncDisc || _isLoading) return;
        _syncDisc = true;
        decimal sub = ReturnLines.Sum(l => l.ReturnAmount);
        OverallDiscountPercent = sub > 0 ? Math.Round(value / sub * 100m, 2) : 0;
        _syncDisc = false;
        RecalculateAll();
    }

    partial void OnExOverallDiscountPercentChanged(decimal value)
    {
        if (_syncExDisc || _isLoading) return;
        _syncExDisc = true;
        decimal sub = ExchangeLines.Sum(l => l.Amount);
        ExOverallDiscountAmount = sub > 0 ? Math.Round(sub * value / 100m, 2) : 0;
        _syncExDisc = false;
        RecalculateAll();
    }

    partial void OnExOverallDiscountAmountChanged(decimal value)
    {
        if (_syncExDisc || _isLoading) return;
        _syncExDisc = true;
        decimal sub = ExchangeLines.Sum(l => l.Amount);
        ExOverallDiscountPercent = sub > 0 ? Math.Round(value / sub * 100m, 2) : 0;
        _syncExDisc = false;
        RecalculateAll();
    }

    /// <summary>
    /// Real-world default: goods returned as damaged or defective should NOT re-enter
    /// sellable stock — pre-select "damage_stock" so the server routes them to the
    /// damage / dead-stock register. Operator may still override the disposition.
    /// </summary>
    partial void OnReasonCodeChanged(string value)
    {
        if (_isLoading) return;
        DamageDisposition = value switch
        {
            "damaged"              => "damage_stock",
            "manufacturing_defect" => "supplier_return",
            _                      => "restock",
        };
    }

    /// <summary>True when the returned goods leave sellable stock for the store's Dead Stock Inventory.</summary>
    public bool IsDamageDisposition =>
        DamageDisposition is "damage_stock" or "dead_stock" or "supplier_return";

    partial void OnDamageDispositionChanged(string value) => OnPropertyChanged(nameof(IsDamageDisposition));

    // ═══════════════════════════════════════════════════════════════════════════
    // TOTALS + ENGINE DERIVATION
    // ═══════════════════════════════════════════════════════════════════════════
    private void RecalculateAll()
    {
        if (_isLoading) return;

        // Refund side
        decimal rQty = 0, rSub = 0, rTax = 0, rGst = 0;
        foreach (var l in ReturnLines)
        {
            if (l.ReturnQty <= 0) continue;
            decimal lineTotal = Math.Round(l.PerUnitTotal * l.ReturnQty, 2);
            decimal lineTax   = l.GstPercent > 0 ? Math.Round(lineTotal / (1m + l.GstPercent / 100m), 2) : lineTotal;
            rQty += l.ReturnQty; rSub += lineTotal; rTax += lineTax; rGst += lineTotal - lineTax;
        }
        decimal rNet   = rSub - OverallDiscountAmount;
        decimal rFinal = Math.Round(rNet);
        ReturnTotalQty = rQty;
        ReturnTaxable  = Math.Round(rTax, 2);
        ReturnGst      = Math.Round(rGst, 2);
        ReturnFinal    = rFinal;

        // Exchange side
        decimal eQty = 0, eSub = 0;
        foreach (var l in ExchangeLines) { eQty += l.Qty; eSub += l.Amount; }
        decimal eFinal = Math.Round(eSub - ExOverallDiscountAmount);
        ExchangeTotalQty = eQty;
        ExchangeFinal    = IsExchangeMode ? eFinal : 0;

        PriceDifference = IsExchangeMode ? Math.Round(ExchangeFinal - ReturnFinal, 2) : 0;

        DeriveEngine();
    }

    private void DeriveEngine()
    {
        if (!IsExchangeMode)
        {
            ComputedReturnMode = "refund";
            ComputedDirection  = "refund_to_customer";
            SettlementAmount   = ReturnFinal;
        }
        else if (Math.Abs(PriceDifference) <= 0.5m)
        {
            ComputedReturnMode = "exchange";
            ComputedDirection  = "none";
            SettlementAmount   = 0;
        }
        else if (PriceDifference > 0)
        {
            ComputedReturnMode = "exchange_with_diff";
            ComputedDirection  = "collect_from_customer";
            SettlementAmount   = Math.Abs(PriceDifference);
        }
        else
        {
            ComputedReturnMode = "exchange_with_diff";
            ComputedDirection  = "refund_to_customer";
            SettlementAmount   = Math.Abs(PriceDifference);
        }
        UpdateSettlementSummary();
    }

    private void UpdateSettlementSummary()
    {
        SettlementSummary = ComputedDirection switch
        {
            "collect_from_customer" => $"Collect from customer: Rs. {SettlementAmount:N2} (Cash / UPI on save; any unpaid part stays due on account)",
            "refund_to_customer"    => $"Refund to customer: Rs. {SettlementAmount:N2} (choose account on save)",
            _                       => "Even exchange — no settlement",
        };
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // SAVE
    // ═══════════════════════════════════════════════════════════════════════════
    [RelayCommand] public async Task SaveAsync()         => await SaveCoreAsync(false);
    [RelayCommand] public async Task SaveAndPrintAsync() => await SaveCoreAsync(true);

    // Settlement dialog outcomes captured for the current save.
    private PaymentSplitResult?  _collectResult;
    private RefundAccountResult? _refundResult;
    // Exchange difference left unpaid on account (udhaar) + the customer it is held against.
    private decimal                _collectDue;
    private CustomerCaptureResult? _dueCustomer;

    /// <summary>
    /// Shortfalls up to Rs. 0.50 are rounding, not a due — matches the server's
    /// EXCHANGE_DIFF_TOLERANCE (0.5), which accepts them without a dueAmount.
    /// </summary>
    private const decimal MinExchangeDue = 0.51m;

    private Task SaveCoreAsync(bool triggerPrint)
        => RunExclusiveAsync(() => PostSaleReturnAsync(triggerPrint));

    private async Task PostSaleReturnAsync(bool triggerPrint)
    {
        var err = Validate();
        if (err != null) { MessageBox.Show(err, "Validation", MessageBoxButton.OK, MessageBoxImage.Warning); return; }

        // Daily cash-session gate backstop — the store must have today's session open.
        if (!_cashSessionGateOk && !await EnforceCashSessionGateAsync())
        {
            MessageBox.Show(
                "This store has no cash session opened today. Open today's session " +
                "(Cash Management ▸ Cash Tally) before saving this return.",
                "Cash Session Required", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var confirm = MessageBox.Show(
            $"Create sale return ({ComputedReturnMode.Replace('_', ' ')}) for bill #{OriginalBillNo}?\n" +
            $"Return value: Rs. {ReturnFinal:N2}\n" +
            (IsExchangeMode ? $"Exchange value: Rs. {ExchangeFinal:N2}\n{SettlementSummary}" : SettlementSummary),
            "Confirm Sale Return", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes) return;

        _collectResult = null;
        _refundResult  = null;
        _collectDue    = 0m;
        _dueCustomer   = null;

        // Money movement: 0 diff → straight save; positive → Payment & Save (collect);
        // negative → withdraw from a Cash & Bank account (wallet / adjust-next skip both).
        if (ComputedDirection == "collect_from_customer" && SettlementAmount > 0.5m)
        {
            var r = CollectDialogRequested?.Invoke(SettlementAmount, ScopedStoreId);
            if (r == null) { StatusMessage = "Save cancelled — payment not collected."; return; }
            decimal received = decimal.Round(r.CashAmount + r.BankAmount, 2);
            decimal due      = decimal.Round(Math.Max(0m, SettlementAmount - received), 2);
            if (due >= MinExchangeDue)
            {
                // Part / all of the difference stays unpaid on the customer's account (udhaar):
                // the due must be held against a named customer (mobile = identity).
                var customer = CustomerCaptureRequested?.Invoke(new CustomerCaptureRequest
                {
                    Title         = "Exchange Difference Due",
                    Caption       = "Unpaid exchange difference (due on account)",
                    Amount        = due,
                    Hint          = $"Rs. {received:N2} collected now. Rs. {due:N2} stays due on this customer's account " +
                                    "and can be received later from Dues & Receipts.",
                    ConfirmText   = "Keep as Due",
                    PrefillName   = CustomerName,
                    PrefillMobile = CustomerMobile,
                });
                if (customer == null) { StatusMessage = "Save cancelled — customer details are needed for the unpaid amount."; return; }

                var dueConfirm = MessageBox.Show(
                    $"Exchange difference: Rs. {SettlementAmount:N2}\n" +
                    $"Collected now: Rs. {received:N2}\n" +
                    $"Due on account: Rs. {due:N2} — {customer.Name} ({customer.Mobile})\n\nSave this return?",
                    "Confirm Due on Account", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (dueConfirm != MessageBoxResult.Yes) { StatusMessage = "Save cancelled."; return; }

                _collectDue  = due;
                _dueCustomer = customer;
            }
            _collectResult = r;
        }
        else if (ComputedDirection == "refund_to_customer" && SettlementAmount > 0.5m)
        {
            var r = RefundDialogRequested?.Invoke(SettlementAmount, ScopedStoreId);
            if (r == null) { StatusMessage = "Save cancelled — refund account not chosen."; return; }
            // Store-credit customer is applied to the form only after the save succeeds.
            _refundResult = r;
        }

        SetBusy(true, "Saving sale return…");
        try
        {
            var request = BuildPayload();
            var result  = await _salesService.CreateSaleReturnAsync(request);
            if (result.Success)
            {
                // The scope actually used becomes this device's default (super admin).
                if (IsSuperAdmin && SelectedScope != null)
                    _firmSelection.Remember(FirmSelectionScreens.SaleReturn, ScopeOptionKey(SelectedScope));

                var savedRef = result.Data?.ReferenceNumber ?? "Saved";
                // Saved — the customer the credit / due is held for now names this return (print).
                ApplyHeldCustomer();
                SaleReturnPrintData? printData = triggerPrint ? BuildPrintData(savedRef) : null;
                if (printData != null) printData.DocumentId = result.Data?.Id ?? string.Empty;
                StatusMessage = _collectDue >= MinExchangeDue
                    ? $"Sale return {savedRef} created. Rs. {_collectDue:N2} due on account — {CustomerName} ({CustomerMobile})."
                    : $"Sale return {savedRef} created.";
                ResetForm();
                await LoadTodayAsync();
                if (printData != null) PrintRequested?.Invoke(printData, true);
            }
            else { SetError(result.Message ?? "Sale return failed."); }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    /// <summary>
    /// After a successful save, show the customer a store credit / unpaid due is held for.
    /// Never applied before the save, so a failed save keeps the bill's original customer.
    /// </summary>
    private void ApplyHeldCustomer()
    {
        var (name, mobile) = HeldCustomer();
        if (name == null) return;
        CustomerName   = name;
        CustomerMobile = mobile ?? CustomerMobile;
    }

    /// <summary>Customer the counter captured for this save (store credit or unpaid exchange due), if any.</summary>
    private (string? Name, string? Mobile) HeldCustomer() =>
        _refundResult is { IsCredit: true } ? (_refundResult.CustomerName, _refundResult.CustomerMobile)
        : _dueCustomer != null && _collectDue >= MinExchangeDue ? (_dueCustomer.Name, _dueCustomer.Mobile)
        : (null, null);

    private string? Validate()
    {
        if (!IsSaleLoaded || string.IsNullOrEmpty(OriginalSaleId)) return "Search and load a sale bill first.";
        if (ReturnLines.All(l => l.ReturnQty <= 0)) return "Enter return quantity for at least one item.";
        if (IsExchangeMode)
        {
            if (ExchangeLines.Count == 0) return "Add at least one exchange product.";
            if (ExchangeLines.Any(l => l.Qty <= 0)) return "Exchange items must have qty > 0.";
            if (ExchangeLines.Any(l => l.Qty > l.AvailableQty)) return "Exchange item exceeds available stock.";
        }
        return null;
    }

    private CreateSaleReturnRequest BuildPayload()
    {
        var items = ReturnLines.Where(l => l.ReturnQty > 0)
            .Select(l => new SaleReturnItemRequest { ProductId = l.ProductId, Qty = l.ReturnQty }).ToList();

        var req = new CreateSaleReturnRequest
        {
            OriginalSaleId  = OriginalSaleId,
            ReturnMode      = ComputedReturnMode,
            ReturnType      = ReturnType,
            Items           = items,
            ReferenceNumber = string.IsNullOrWhiteSpace(ReferenceNumber) ? null : ReferenceNumber.Trim(),
            ReturnDate      = ReturnDate.ToString("yyyy-MM-ddTHH:mm:ss"),
            Reason          = string.IsNullOrWhiteSpace(Reason) ? null : Reason.Trim(),
            ReasonCode      = string.IsNullOrWhiteSpace(ReasonCode) ? null : ReasonCode,
            DamageDisposition = string.IsNullOrWhiteSpace(DamageDisposition) ? null : DamageDisposition,
            ScopeStoreId     = SelectedScope?.StoreId,
            ScopeWarehouseId = SelectedScope?.WarehouseId,
            OverallDiscountPercent = OverallDiscountPercent,
            OverallDiscountAmount  = OverallDiscountAmount,
            Status          = "completed",
        };

        if (IsExchangeMode)
        {
            req.ExchangeItems = ExchangeLines.Select(l => new SaleReturnExchangeItemRequest
            {
                ProductId       = l.ProductId,
                Qty             = l.Qty,
                Rate            = l.Rate,
                RetailRate      = l.RetailRate,
                GstPercent      = l.GstPercent,
                DiscountPercent = l.DiscountPercent,
            }).ToList();
            req.ExchangeOverallDiscountPercent = ExOverallDiscountPercent;
            req.ExchangeOverallDiscountAmount  = ExOverallDiscountAmount;
        }

        string? notes = string.IsNullOrWhiteSpace(SettlementNotes) ? null : SettlementNotes.Trim();

        if (ComputedDirection == "none" || SettlementAmount <= 0)
        {
            // Even exchange / zero difference → save with no banking movement.
            req.Settlement = new SaleReturnSettlementRequest { Type = "none", Direction = "none", Amount = 0 };
        }
        else if (_collectResult != null)
        {
            // Positive difference — customer paid via the Payment & Save dialog.
            var splits = new List<CollectSplitRequest>();
            if (_collectResult.CashAmount > 0)
                splits.Add(new CollectSplitRequest { Method = "cash", AccountId = _collectResult.CashAccountId, Amount = _collectResult.CashAmount });
            if (_collectResult.BankAmount > 0)
                splits.Add(new CollectSplitRequest { Method = "upi", AccountId = _collectResult.BankAccountId, Amount = _collectResult.BankAmount });

            bool cashDominant = _collectResult.CashAmount >= _collectResult.BankAmount;
            bool hasDue = _collectDue >= MinExchangeDue && _dueCustomer != null;
            req.Settlement = new SaleReturnSettlementRequest
            {
                Type      = cashDominant ? "cash" : "bank",
                Direction = "collect_from_customer",
                // Full difference = collected now (splits) + unpaid on account (dueAmount).
                Amount    = decimal.Round(_collectResult.CashAmount + _collectResult.BankAmount + (hasDue ? _collectDue : 0m), 2),
                AccountId = cashDominant ? _collectResult.CashAccountId : _collectResult.BankAccountId,
                RefundMode = cashDominant ? "cash" : "upi",
                CollectSplits = splits.Count > 0 ? splits : null,
                DueAmount      = hasDue ? _collectDue : null,
                CustomerName   = hasDue ? _dueCustomer!.Name : null,
                CustomerMobile = hasDue ? _dueCustomer!.Mobile : null,
                Notes     = notes,
            };
        }
        else if (_refundResult is { IsCredit: true })
        {
            // Store credit — no money leaves the drawer; credit is held against the customer's mobile.
            req.Settlement = new SaleReturnSettlementRequest
            {
                Type           = "wallet",
                Direction      = "refund_to_customer",
                Amount         = SettlementAmount,
                RefundMode     = RefundMethods.Credit,
                CustomerName   = _refundResult.CustomerName,
                CustomerMobile = _refundResult.CustomerMobile,
                Notes          = notes,
            };
        }
        else if (_refundResult != null)
        {
            // Negative difference — refund withdrawn from a chosen Cash & Bank account.
            req.Settlement = new SaleReturnSettlementRequest
            {
                Type      = _refundResult.Method == "cash" ? "cash" : "bank",
                Direction = "refund_to_customer",
                Amount    = SettlementAmount,
                AccountId = _refundResult.AccountId,
                RefundMode = _refundResult.Method,
                Notes     = notes,
            };
        }
        else
        {
            // Fallback — save-time dialog was skipped (e.g. no handler). Default to cash.
            req.Settlement = new SaleReturnSettlementRequest
            {
                Type      = "cash",
                Direction = ComputedDirection,
                Amount    = SettlementAmount,
                RefundMode = "cash",
                Notes     = notes,
            };
        }

        return req;
    }

    private SaleReturnPrintData BuildPrintData(string returnNo) => new()
    {
        FirmName       = "Perfect Wholesaler",
        ReturnNo       = returnNo,
        ReturnDate     = ReturnDate,
        OriginalBillNo   = OriginalBillNo,
        OriginalBillDate = OriginalBillDate,
        OriginalBillTotal = OriginalTotal,
        ReturnMode     = ComputedReturnMode,
        ReasonCode     = ReasonCode,
        Reason         = Reason,
        StoreName      = ResolveScopeName(),
        Disposition    = DamageDisposition,
        CustomerName   = CustomerName,
        CustomerMobile = CustomerMobile,
        CustomerGstin  = CustomerGstin,
        SettlementType = SettlementType,
        SettlementDirection = ComputedDirection,
        SettlementBreakdown = BuildSettlementBreakdown(),
        ReturnTotal     = ReturnFinal,
        ExchangeTotal   = ExchangeFinal,
        PriceDifference = PriceDifference,
        SettlementAmount = SettlementAmount,
        TotalQty        = ReturnTotalQty,
        BillDiscount    = OverallDiscountAmount,
        MoneyMoved      = MoneyMovedNow(),
        OriginalItems = ReturnLines.Select((l, i) => new SaleReturnPrintRow
        {
            No = i + 1, ProductName = l.ProductName, Qty = l.SoldQty, Rate = l.PerUnitTotal, Unit = l.Unit,
            Amount = Math.Round(l.PerUnitTotal * l.SoldQty, 2),
        }).ToList(),
        Items = ReturnLines.Where(l => l.ReturnQty > 0).Select((l, i) => new SaleReturnPrintRow
        {
            No = i + 1, ProductName = l.ProductName, Qty = l.ReturnQty, Rate = l.PerUnitTotal, Amount = l.ReturnAmount,
            Unit = l.Unit, GstPercent = l.GstPercent, Taxable = TaxableOf(l.ReturnAmount, l.GstPercent),
            Gst = l.ReturnAmount - TaxableOf(l.ReturnAmount, l.GstPercent),
        }).ToList(),
        ExchangeItems = IsExchangeMode
            ? ExchangeLines.Select((l, i) => new SaleReturnPrintRow
              { No = i + 1, ProductName = l.ProductName, Qty = l.Qty, Rate = l.Rate, Amount = l.Amount, Unit = l.Unit }).ToList()
            : new List<SaleReturnPrintRow>(),
    };

    private static decimal TaxableOf(decimal inclusive, decimal gstPercent) =>
        gstPercent > 0 ? Math.Round(inclusive / (1m + gstPercent / 100m), 2) : inclusive;

    /// <summary>Money refunded or collected with this save (store credit and unpaid dues move nothing).</summary>
    private decimal MoneyMovedNow()
    {
        if (ComputedDirection == "collect_from_customer")
            return _collectResult != null ? _collectResult.CashAmount + _collectResult.BankAmount : Math.Max(0, SettlementAmount - _collectDue);
        return _refundResult is { IsCredit: true } ? 0 : SettlementAmount;
    }

    private static decimal MoneyMovedOf(SaleReturnDetail d)
    {
        var s = d.Settlement;
        if (s.IsCollect)
            return s.CollectSplits.Count > 0
                ? s.CollectSplits.Where(x => !IsCreditTender(x.Method)).Sum(x => x.Amount)
                : Math.Max(0, s.Amount - s.Due);
        return IsCreditTender(s.Type) || IsCreditTender(s.RefundMode) ? 0 : s.Amount;
    }

    private static bool IsCreditTender(string value) => value.Contains("credit", StringComparison.OrdinalIgnoreCase);

    private string ResolveScopeName()
    {
        if (!IsSuperAdmin) return ScopeStoreName;
        var label = SelectedScope?.Label ?? string.Empty;
        return label.Replace("🏪", string.Empty).Replace("🏬", string.Empty).Trim();
    }

    /// <summary>Human-readable per-tender settlement lines for the printed credit note.</summary>
    private List<string> BuildSettlementBreakdown()
    {
        var lines = new List<string>();
        if (_collectResult != null)
        {
            if (_collectResult.CashAmount > 0)
                lines.Add($"Cash Rs. {_collectResult.CashAmount:N2} → {_collectResult.CashAccountName}");
            if (_collectResult.BankAmount > 0)
                lines.Add($"UPI Rs. {_collectResult.BankAmount:N2} → {_collectResult.BankAccountName}");
            if (_collectDue >= MinExchangeDue && _dueCustomer != null)
                lines.Add($"Due on account Rs. {_collectDue:N2} — {_dueCustomer.Name} ({_dueCustomer.Mobile})");
        }
        else if (_refundResult is { IsCredit: true })
        {
            lines.Add($"Store credit Rs. {SettlementAmount:N2} to {_refundResult.CustomerName} ({_refundResult.CustomerMobile})");
        }
        else if (_refundResult != null)
        {
            lines.Add($"Refunded Rs. {SettlementAmount:N2} from {_refundResult.AccountName} ({_refundResult.Method})");
        }
        else if (ComputedDirection == "none" || SettlementAmount <= 0)
        {
            lines.Add("Even exchange — no settlement");
        }
        else
        {
            lines.Add($"{SettlementSummary}");
        }
        return lines;
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // RESET
    // ═══════════════════════════════════════════════════════════════════════════
    [RelayCommand]
    public void Reset() => ResetForm();

    private void ResetForm()
    {
        _isLoading = true;
        ReturnLines.Clear();
        ExchangeLines.Clear();
        SearchResults.Clear();
        ExchangeSearchResults.Clear();
        IsSearchDropdownOpen = false;
        IsExchangeDropdownOpen = false;
        SearchQuery   = string.Empty;
        ExchangeSearch = string.Empty;

        IsSaleLoaded     = false;
        OriginalSaleId   = string.Empty;
        OriginalBillNo   = string.Empty;
        OriginalBillDate = string.Empty;
        CustomerName     = string.Empty;
        CustomerMobile   = string.Empty;
        CustomerGstin    = string.Empty;
        CustomerAddress  = string.Empty;
        OriginalTotal    = 0;
        SaleType         = string.Empty;
        _hasCustomer     = false;

        Mode             = "refund";
        IsExchangeMode   = false;
        ReturnType       = "invoice";
        ReturnDate       = POS.Client.Helpers.IstDateTime.Instant;
        Reason           = string.Empty;
        ReasonCode       = "other";
        DamageDisposition = "restock";
        ReferenceNumber  = string.Empty;
        SettlementType   = "cash";
        RefundMode       = "cash";
        SettlementNotes  = string.Empty;
        OverallDiscountPercent = 0; OverallDiscountAmount = 0;
        ExOverallDiscountPercent = 0; ExOverallDiscountAmount = 0;

        ReturnTotalQty = 0; ReturnTaxable = 0; ReturnGst = 0; ReturnFinal = 0;
        ExchangeTotalQty = 0; ExchangeFinal = 0; PriceDifference = 0;
        ComputedReturnMode = "refund"; ComputedDirection = "refund_to_customer";
        SettlementAmount = 0; SettlementSummary = string.Empty;
        _isLoading = false;
        ClearError();
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // RIGHT PANEL
    // ═══════════════════════════════════════════════════════════════════════════
    partial void OnIsPastReturnsPanelVisibleChanged(bool value) { if (value) _ = LoadTodayAsync(); }
    partial void OnFilterRefChanged(string value)  => ApplyTodayFilter();
    partial void OnFilterTextChanged(string value) => ApplyTodayFilter();

    [RelayCommand] public void TogglePastReturnsPanel() => IsPastReturnsPanelVisible = !IsPastReturnsPanelVisible;
    [RelayCommand] public async Task RefreshTodayAsync() => await LoadTodayAsync();

    [RelayCommand]
    public void ClearTodayFilter() { FilterRef = string.Empty; FilterText = string.Empty; ApplyTodayFilter(); }

    private async Task LoadTodayAsync()
    {
        IsTodayLoading = true;
        try
        {
            var today  = POS.Client.Helpers.IstDateTime.Today;
            var result = await _salesService.GetSaleReturnsAsync(today, today, 1, 200);
            _allToday.Clear();
            _allToday.AddRange(result.Items.OrderByDescending(r => r.ReturnDate));
            TodayCount = _allToday.Count;
            TodayTotal = _allToday.Where(r => !string.Equals(r.Status, "cancelled", StringComparison.OrdinalIgnoreCase))
                                  .Sum(r => r.GrandTotal);
            ApplyTodayFilter();
        }
        catch { }
        finally { IsTodayLoading = false; }
    }

    private void ApplyTodayFilter()
    {
        const StringComparison ci = StringComparison.OrdinalIgnoreCase;
        IEnumerable<SaleReturnListItem> q = _allToday;
        if (!string.IsNullOrWhiteSpace(FilterRef))
            q = q.Where(r => r.ReferenceNumber.Contains(FilterRef.Trim(), ci) || r.BillNo.ToString().Contains(FilterRef.Trim()));
        if (!string.IsNullOrWhiteSpace(FilterText))
            q = q.Where(r => r.CustomerName.Contains(FilterText.Trim(), ci) || r.ReturnDate.ToString("dd/MM/yy").Contains(FilterText.Trim(), ci));
        TodayReturns.Clear();
        foreach (var r in q) TodayReturns.Add(r);
    }

    // ── View (read-only modal) ──────────────────────────────────────────────────
    [RelayCommand]
    public async Task ViewReturnAsync(SaleReturnListItem? row)
    {
        if (row == null || string.IsNullOrEmpty(row.Id)) return;
        SetBusy(true, "Loading return…");
        try
        {
            var detail = await _salesService.GetSaleReturnByIdAsync(row.Id);
            if (detail == null) { SetError("Return not found."); return; }
            ViewReturnRequested?.Invoke(detail);
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    [RelayCommand]
    public async Task ReprintReturnAsync(SaleReturnListItem? row)
    {
        if (row == null || string.IsNullOrEmpty(row.Id)) return;
        SetBusy(true, "Loading return for print…");
        try
        {
            var detail = await _salesService.GetSaleReturnByIdAsync(row.Id);
            if (detail == null) { SetError("Return not found."); return; }
            PrintRequested?.Invoke(BuildPrintFromDetail(detail), false);
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    private static List<string> BreakdownFromDetail(SaleReturnDetail d)
    {
        var s = d.Settlement;
        var lines = new List<string>();
        if (s.CollectSplits.Count > 0)
        {
            foreach (var sp in s.CollectSplits.Where(x => x.Amount > 0))
                lines.Add($"{sp.Method.ToUpperInvariant()} Rs. {sp.Amount:N2} → {sp.Account?.Name ?? sp.Method}");
        }
        else if (s.Direction == "refund_to_customer" && s.Amount > 0)
        {
            var acct = s.Account?.Name;
            lines.Add(string.IsNullOrWhiteSpace(acct)
                ? $"Refunded Rs. {s.Amount:N2} ({(string.IsNullOrWhiteSpace(s.RefundMode) ? s.Type : s.RefundMode)})"
                : $"Refunded Rs. {s.Amount:N2} from {acct} ({(string.IsNullOrWhiteSpace(s.RefundMode) ? s.Type : s.RefundMode)})");
        }
        else if (s.Direction == "collect_from_customer" && s.Amount > 0)
        {
            lines.Add($"Collected Rs. {s.Amount:N2} ({(string.IsNullOrWhiteSpace(s.RefundMode) ? s.Type : s.RefundMode)})");
        }
        else
        {
            lines.Add("Even exchange — no settlement");
        }
        return lines;
    }

    /// <summary>Printable sale-return slip from a loaded return (also used by the reports to reprint).</summary>
    public static SaleReturnPrintData BuildPrintFromDetail(SaleReturnDetail d) => new()
    {
        FirmName       = "Perfect Wholesaler",
        ReturnNo       = d.ReferenceNumber,
        ReturnDate     = d.ReturnDate,
        OriginalBillNo = d.BillNo > 0 ? d.BillNo.ToString() : (d.OriginalSale?.BillNo.ToString() ?? string.Empty),
        ReturnMode     = d.ReturnMode,
        ReasonCode     = d.ReasonCode,
        Reason         = d.Reason,
        StoreName      = d.Store?.Name ?? string.Empty,
        Disposition    = d.DamageDisposition,
        CustomerName   = d.Customer?.Name   ?? "Walk-in",
        CustomerMobile = d.Customer?.Mobile ?? string.Empty,
        CustomerGstin  = d.Customer?.Gstin  ?? string.Empty,
        SettlementType = d.Settlement.Type,
        SettlementDirection = d.Settlement.Direction,
        SettlementBreakdown = BreakdownFromDetail(d),
        ReturnTotal     = d.Summary.GrandTotal > 0 ? d.Summary.GrandTotal : d.Summary.FinalAmount,
        ExchangeTotal   = d.ExchangeSummary.FinalAmount,
        PriceDifference = d.PriceDifference,
        SettlementAmount = d.Settlement.Amount,
        TotalQty        = d.TotalQty,
        DocumentId      = d.Id,
        BillDiscount    = d.Summary.OverallDiscountAmount,
        MoneyMoved      = MoneyMovedOf(d),
        // Rates as on the slip printed at the counter: a returned line shows what each piece is worth back,
        // an exchange line the rate it was entered at.
        Items = d.Items.Select((it, i) => new SaleReturnPrintRow
        {
            No = i + 1, ProductName = BillDetailFormat.ItemName(it.ProductName, i + 1), Qty = it.Qty,
            Rate = it.Qty > 0 ? Math.Round(it.TotalAmount / it.Qty, 4) : it.UnitRate, Amount = it.TotalAmount,
            GstPercent = it.GstPercent, Taxable = it.TaxableAmount > 0 ? it.TaxableAmount : null, Gst = it.GstAmount,
        }).ToList(),
        ExchangeItems = d.ExchangeItems.Select((it, i) => new SaleReturnPrintRow
        {
            No = i + 1, ProductName = BillDetailFormat.ItemName(it.ProductName, i + 1), Qty = it.Qty,
            Rate = it.RateWithoutGst > 0 ? it.RateWithoutGst : it.UnitRate, Amount = it.TotalAmount,
        }).ToList(),
    };

    [RelayCommand]
    public async Task CancelReturnAsync(SaleReturnListItem? row)
    {
        if (row == null || string.IsNullOrEmpty(row.Id)) return;
        if (string.Equals(row.Status, "cancelled", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show("This return is already cancelled.", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var confirm = MessageBox.Show(
            $"Cancel sale return {row.ReferenceNumber}?\nStock + ledger effects are reversed. This cannot be undone.",
            "Confirm Cancel", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes) return;

        SetBusy(true, "Cancelling return…");
        try
        {
            var result = await _salesService.CancelSaleReturnAsync(row.Id);
            if (result.Success) { StatusMessage = $"Return {row.ReferenceNumber} cancelled."; await LoadTodayAsync(); }
            else SetError(result.Message ?? "Cancel failed.");
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    // ── Export (Excel / PDF) ───────────────────────────────────────────
    public bool CanExport => _permissions.CanExport(AppModules.Sales);

    public string ExportTitle => "Sale Returns";

    public IReadOnlyList<ExportColumn> ExportColumns { get; } = ExportColumnBuilder.For<SaleReturnListItem>()
        .Text("Return #", r => r.ReferenceNumber)
        .Integer("Bill #", r => r.BillNo)
        .Date("Date", r => r.ReturnDate)
        .Text("Customer", r => r.CustomerName)
        .Currency("Total", r => r.GrandTotal, ExportTotal.Sum)
        .Text("Mode", r => r.ReturnMode)
        .Text("Status", r => r.Status)
        .Build();

    public IReadOnlyList<(string, string)> ExportFilterSummary() =>
        new[] { ("Date", POS.Client.Helpers.IstDateTime.Today.ToString("dd-MM-yyyy")) };

    public async Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        var result = await _salesService.GetSaleReturnsAsync(POS.Client.Helpers.IstDateTime.Today, POS.Client.Helpers.IstDateTime.Today, page, pageSize);
        return new ExportPage(result.Items.Cast<object>().ToList(), result.TotalCount);
    }

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
