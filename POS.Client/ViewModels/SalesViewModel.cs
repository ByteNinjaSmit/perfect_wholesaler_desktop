using System.Collections.ObjectModel;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Models.BillDetail;
using POS.Client.Helpers.BillDetail;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Billing;

namespace POS.Client.ViewModels;

public partial class SalesViewModel : BaseViewModel
{
    private readonly IProductService _productService;
    private readonly ICustomerService _customerService;
    private readonly ICashSessionService _cashSessionService;
    private readonly IFirmSelectionStore _firmSelection;
    private readonly IPermissionService _permissions;

    /// <summary>
    /// How this screen bills: store Sale Invoice (retail) or head-office Warehouse Selling
    /// (wholesale). Everything mode-specific is read from here — see <see cref="SaleBillingProfile"/>.
    /// </summary>
    public SaleBillingProfile Profile { get; }

    private ISaleBillingApi Api => Profile.Api;

    // ── Mode-dependent bindings (get-only, constant for the life of the screen) ──
    public string Title                 => Profile.Title;
    public bool   IsWarehouseMode       => Profile.IsWarehouse;
    public string ModeBadge             => Profile.IsWarehouse ? SaleBillingModes.WarehouseModeBadge : string.Empty;
    public bool   ShowSalesman          => Profile.ShowSalesman;
    public bool   RequiresNamedCustomer => Profile.RequiresNamedCustomer;
    /// <summary>Red " *" appended to the customer name / mobile labels when they are mandatory.</summary>
    public string RequiredMarkText      => Profile.RequiresNamedCustomer ? SaleBillingModes.RequiredMark : string.Empty;

    /// <summary>The Sale Return shortcut: always on for retail; Warehouse Selling needs the Returns module.</summary>
    public bool CanOpenSaleReturn => !Profile.SaleReturnNeedsReturnsModule || _permissions.HasModule(AppModules.Returns);

    /// <summary>Wholesale rate applies for the whole screen in Warehouse Selling; there is no per-bill toggle.</summary>
    public bool IsWholesale => Profile.UsesWholesaleRate;

    /// <summary>
    /// The header "Firm" picker is for store billing only. Warehouse Selling has exactly one warehouse,
    /// resolved from the server automatically, so there is nothing to choose.
    /// </summary>
    public bool ShowFirmSelector => !Profile.IsWarehouse;

    // True once the operator typed a deposit ("जमा रक्कम"); until then the deposit is the bill default.
    private bool _depositEdited;

    private bool IsCreditLikeBill => BillType == "Credit" || IsCredit;

    /// <summary>
    /// Unpaid amount of the bill as it would be saved. Warehouse Selling follows the Payment &amp; Save
    /// dialog's own prefill (deposit shortfall / Credit tender), so label and dialog always agree;
    /// retail keeps the deposit-vs-total shortfall.
    /// </summary>
    public decimal PendingAmount => Profile.DepositDrivesPayment
        ? CurrentTenderPrefill.Credit
        : Math.Max(0m, GrandTotal - ReceivedAmount);

    /// <summary>
    /// Starting split of the Payment &amp; Save dialog. Warehouse Selling: typed deposit = paid, shortfall
    /// = Credit, ticked Credit checkbox = all Credit. Retail: the bill type alone (unchanged behaviour).
    /// </summary>
    public TenderPrefill CurrentTenderPrefill => PaymentTenderPrefill.Compute(
        GrandTotal,
        BillType,
        Profile.DepositDrivesPayment && IsCredit,
        Profile.DepositDrivesPayment && _depositEdited ? ReceivedAmount : null);

    /// <summary>
    /// Re-derives the deposit panel: change to return (deposit above the bill, Warehouse Selling) and
    /// the pending label. Safe to call from any property-changed handler.
    /// </summary>
    private void RefreshDepositPanel()
    {
        if (Profile.DepositDrivesPayment) ReturnAmount = PaymentTenderPrefill.Change(ReceivedAmount, GrandTotal);
        OnPropertyChanged(nameof(PendingAmount));
    }

    partial void OnBillTypeChanged(string value) => ApplyDefaultDeposit();

    partial void OnIsCreditChanged(bool value) => ApplyDefaultDeposit();

    /// <summary>
    /// Warehouse Selling: until the operator types a deposit, it follows the bill — the full total for a
    /// cash/UPI bill, zero for a credit bill (nothing is received yet). Retail keeps the deposit at the total.
    /// </summary>
    private void ApplyDefaultDeposit()
    {
        if (Profile.DepositDrivesPayment && !_depositEdited)
        {
            _syncingReceived = true;
            ReceivedAmount = IsCreditLikeBill ? 0m : GrandTotal;
            _syncingReceived = false;
        }
        RefreshDepositPanel();
    }

    // True once the initial (programmatic) firm selection is done for a super admin —
    // from then on a firm change is the user's choice and is remembered per device.
    private bool _firmMemoryReady;

    // Daily cash-session gate: billing is allowed only when the selected store
    // has a cash session opened *today* (IST). Re-evaluated on init, on store
    // switch and as a save backstop. See CashSessionGate.
    private bool _cashSessionGateOk;
    // True once InitAsync has run its first gate check — suppresses a duplicate
    // gate run from OnSelectedStoreChanged firing while stores are first loaded.
    private bool _cashSessionGateInitialized;

    // ── Store / Firm ──────────────────────────────────────────────
    [ObservableProperty] private ObservableCollection<Store> _stores      = new();
    [ObservableProperty] private Store?                      _selectedStore;
    [ObservableProperty] private bool                        _storeComboEnabled = true;

    // ── Customer fields ───────────────────────────────────────────
    [ObservableProperty] private string _customerEnglishName = string.Empty;
    [ObservableProperty] private string _customerMarathiName = string.Empty;
    [ObservableProperty] private string _customerAddress     = string.Empty;
    [ObservableProperty] private string _customerMobile      = string.Empty;
    [ObservableProperty] private string _customerAadhar      = string.Empty;
    [ObservableProperty] private string _customerGstin       = string.Empty;

    // ── Bill header ───────────────────────────────────────────────
    [ObservableProperty] private DateTime  _billDate = POS.Client.Helpers.IstDateTime.Instant;
    [ObservableProperty] private string    _billType = "Cash";
    [ObservableProperty] private DateTime? _dueDate;
    [ObservableProperty] private bool      _isCredit;
    [ObservableProperty] private string    _billNo = string.Empty;

    // ── Reference / extras ────────────────────────────────────────
    [ObservableProperty] private string  _refBillPerson = string.Empty;
    [ObservableProperty] private string  _refBillNo     = string.Empty;
    [ObservableProperty] private string  _narration     = string.Empty;

    // ── Salesman (optional — drives staff incentive) ──────────────
    // Code typed by the operator; Name is the resolved feedback; Id is the
    // resolved staff reference sent alongside the code (server re-resolves).
    [ObservableProperty] private string  _salesmanCode  = string.Empty;
    [ObservableProperty] private string  _salesmanName  = string.Empty;
    private string? _salesmanId;

    // ── Product entry row ─────────────────────────────────────────
    [ObservableProperty] private string  _productSearch         = string.Empty;
    [ObservableProperty] private bool    _isFullSearch;
    [ObservableProperty] private decimal _entryQty              = 1;
    [ObservableProperty] private decimal _entryFreeQty;
    [ObservableProperty] private decimal _entryRateWithGst;
    [ObservableProperty] private decimal _entryDiscountPercent;
    [ObservableProperty] private decimal _entryDiscountAmount;
    [ObservableProperty] private decimal _entryGstPercent;
    [ObservableProperty] private string  _selectedProductDisplay = string.Empty;
    [ObservableProperty] private bool    _isSearchDropdownOpen;

    // Currently loaded product (from store inventory)
    private string  _currentProductId    = string.Empty;
    private string  _currentProductName  = string.Empty;
    private string  _currentProductUnit  = string.Empty;
    private decimal _currentAvailableQty = 0;
    private decimal _currentMrp          = 0;

    // Live-search debounce + cancellation — collapses a burst of keystrokes into
    // a single request and cancels superseded ones in flight.
    private readonly DispatcherTimer     _searchDebounce;
    private CancellationTokenSource?     _searchCts;

    // Currently selected batch (null = server FIFO)
    private string?  _currentBatchId     = null;
    private decimal  _currentPurchaseRate = 0;
    private decimal  _currentWholesaleRate = 0;
    private bool    _syncingLineDiscount;
    private bool    _syncingReceived;

    // Batch prefetch — warmed while the user is still searching so the batch
    // dialog opens instantly on Enter instead of waiting on a fresh round-trip.
    private string?                       _batchPrefetchKey;
    private Task<List<InventoryBatch>>?   _batchPrefetchTask;

    // ── Footer ────────────────────────────────────────────────────
    [ObservableProperty] private decimal _receivedAmount;
    [ObservableProperty] private decimal _returnAmount;
    [ObservableProperty] private decimal _lineDiscountPercent;
    [ObservableProperty] private decimal _lineDiscountAmount;
    [ObservableProperty] private decimal _freightCharges;

    // ── Totals ────────────────────────────────────────────────────
    [ObservableProperty] private decimal _totalQty;
    [ObservableProperty] private decimal _totalMrp;
    [ObservableProperty] private decimal _taxableAmount;
    [ObservableProperty] private decimal _cgst;
    [ObservableProperty] private decimal _sgst;
    [ObservableProperty] private decimal _cess;
    [ObservableProperty] private decimal _totalDiscount;
    [ObservableProperty] private decimal _roundOff;
    [ObservableProperty] private decimal _grandTotal;
    [ObservableProperty] private decimal _lastBillAmount;

    // ── Selected grid row (for keyboard edit / delete) ───────────
    [ObservableProperty] private SaleInvoiceItem? _selectedInvoiceItem;

    // ── UI state ──────────────────────────────────────────────────
    [ObservableProperty] private bool    _isPastBillsPanelVisible;
    [ObservableProperty] private string  _printerStatus     = Helpers.PrintOutput.StatusText();
    [ObservableProperty] private string  _internetStatus    = "Online";
    [ObservableProperty] private bool    _isTodaySalesLoading;
    [ObservableProperty] private int     _todayBillCount;
    [ObservableProperty] private decimal _todayGrandTotal;

    // ── Today's-Sales live filters (client-side, instant per keystroke) ──
    [ObservableProperty] private string _filterBillNo = string.Empty;
    [ObservableProperty] private string _filterAmount = string.Empty;
    [ObservableProperty] private string _filterText   = string.Empty;
    [ObservableProperty] private string _filterAny    = string.Empty;
    [ObservableProperty] private bool   _showCreditOnly;

    // Full unfiltered snapshot of today's bills; TodaySales is the filtered view.
    private readonly List<SaleInvoice> _allTodaySales = new();

    public ObservableCollection<SaleInvoiceItem>    InvoiceItems         { get; } = new();
    public ObservableCollection<Customer>           CustomerSuggestions  { get; } = new();
    public ObservableCollection<StoreProductLookup> ProductSearchResults { get; } = new();
    public ObservableCollection<SaleInvoice>        TodaySales           { get; } = new();
    public List<string> BillTypes { get; } = new() { "Cash", "Credit", "UPI", "Estimate" };

    [ObservableProperty] private SaleInvoice? _selectedTodaySale;

    private int? _selectedCustomerId;

    // Set when a held draft is loaded for editing → re-save updates it in place
    // (same bill no) instead of creating a new bill. Cleared on reset.
    private string? _loadedDraftId;

    public SalesViewModel(
        IProductService  productService,
        ICustomerService customerService,
        ICashSessionService cashSessionService,
        IFirmSelectionStore firmSelection,
        IPermissionService permissions,
        SaleBillingProfile profile)
    {
        _productService  = productService;
        _customerService = customerService;
        _cashSessionService = cashSessionService;
        _firmSelection   = firmSelection;
        _permissions     = permissions;
        Profile          = profile;

        var clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        clockTimer.Tick += (_, _) => BillDate = POS.Client.Helpers.IstDateTime.Instant;
        clockTimer.Start();

        // 180 ms after the last keystroke fires one search — scanner/typing bursts
        // no longer spray a request per character.
        _searchDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
        _searchDebounce.Tick += (_, _) =>
        {
            _searchDebounce.Stop();
            var q = ProductSearch?.Trim() ?? string.Empty;
            if (q.Length >= 2) _ = LiveSearchAsync(q);
        };
    }

    // ═══════════════════════════════════════════════════════════════
    // INIT
    // ═══════════════════════════════════════════════════════════════

    [RelayCommand]
    public async Task InitAsync()
    {
        try
        {
            await LoadLocationsAsync();

            // Daily cash-session gate (retail only) — block billing before the form loads when
            // the store has no session opened today (or a stale one still open).
            if (Profile.UsesCashSessionGate && !await EnforceCashSessionGateAsync()) return;

            BillNo = await Api.GetNextBillNoAsync();
            if (string.IsNullOrEmpty(BillNo))
                BillNo = FallbackBillNo();
            BillDate = POS.Client.Helpers.IstDateTime.Instant;
            ResetEntryFields();
        }
        catch (Exception ex)
        {
            BillNo = FallbackBillNo();
            if (Profile.IsWarehouse && string.IsNullOrEmpty(SelectedStore?.Id))
                SetStatus($"{Profile.NoLocationMessage} ({ex.Message})");
        }
        _ = LoadTodaySalesAsync();
    }

    private string FallbackBillNo()
        => $"{Profile.BillNoFallbackPrefix}-{POS.Client.Helpers.IstDateTime.Instant:yyyyMMdd}-001";

    [RelayCommand]
    public async Task RefreshTodaySalesAsync() => await LoadTodaySalesAsync();

    private async Task LoadTodaySalesAsync()
    {
        IsTodaySalesLoading = true;
        try
        {
            var sales = await Api.GetTodayListAsync(SelectedStore?.Id);
            _allTodaySales.Clear();
            _allTodaySales.AddRange(sales.OrderByDescending(s => s.BillDate));
            // Header totals always reflect the full day, not the filtered view.
            // Held (draft) bills moved no stock or money yet, so they are not counted as sales.
            var finalised = _allTodaySales.Where(s => !string.Equals(s.Status, "draft", StringComparison.OrdinalIgnoreCase)).ToList();
            TodayBillCount  = finalised.Count;
            TodayGrandTotal = finalised.Sum(s => s.GrandTotal);
            ApplyTodayFilter();
        }
        catch { /* silently ignore — panel shows empty state */ }
        finally { IsTodaySalesLoading = false; }
    }

    // ── Live filtering ────────────────────────────────────────────
    partial void OnFilterBillNoChanged(string value) => ApplyTodayFilter();
    partial void OnFilterAmountChanged(string value) => ApplyTodayFilter();
    partial void OnFilterTextChanged(string value)   => ApplyTodayFilter();
    partial void OnFilterAnyChanged(string value)    => ApplyTodayFilter();
    partial void OnShowCreditOnlyChanged(bool value) => ApplyTodayFilter();

    [RelayCommand]
    public void ToggleCreditFilter() => ShowCreditOnly = !ShowCreditOnly;

    [RelayCommand]
    public void ClearTodayFilter()
    {
        FilterBillNo   = string.Empty;
        FilterAmount   = string.Empty;
        FilterText     = string.Empty;
        FilterAny      = string.Empty;
        ShowCreditOnly = false;
        // setters trigger ApplyTodayFilter; ensure one final pass
        ApplyTodayFilter();
    }

    private void ApplyTodayFilter()
    {
        IEnumerable<SaleInvoice> q = _allTodaySales;

        const StringComparison ci = StringComparison.OrdinalIgnoreCase;

        if (ShowCreditOnly)
            q = q.Where(s => s.IsCredit
                          || string.Equals(s.PaymentMethod, "credit", ci));

        if (!string.IsNullOrWhiteSpace(FilterBillNo))
            q = q.Where(s => (s.BillNo ?? string.Empty).Contains(FilterBillNo.Trim(), ci));

        if (!string.IsNullOrWhiteSpace(FilterAmount))
        {
            var amt = FilterAmount.Trim();
            q = q.Where(s => s.GrandTotal.ToString("0.##").Contains(amt)
                          || s.GrandTotal.ToString("0").Contains(amt));
        }

        if (!string.IsNullOrWhiteSpace(FilterText))
        {
            var t = FilterText.Trim();
            q = q.Where(s => (s.CustomerEnglishName ?? string.Empty).Contains(t, ci)
                          || (s.CustomerMobile ?? string.Empty).Contains(t, ci)
                          || s.BillDate.ToString("dd/MM/yy hh:mm tt").Contains(t, ci));
        }

        if (!string.IsNullOrWhiteSpace(FilterAny))
        {
            var a = FilterAny.Trim();
            q = q.Where(s => (s.DisplayLine ?? string.Empty).Contains(a, ci));
        }

        TodaySales.Clear();
        foreach (var s in q) TodaySales.Add(s);
    }

    partial void OnIsPastBillsPanelVisibleChanged(bool value)
    {
        if (value) _ = LoadTodaySalesAsync();
    }

    partial void OnSelectedStoreChanged(Store? value)
    {
        // Re-scope today's bills to the newly selected store.
        if (value != null)
        {
            _ = LoadTodaySalesAsync();
            // Re-run the daily cash-session gate against the newly selected store
            // (super admin switching firms in the invoice header). Skipped during
            // the initial store load — InitAsync owns the first check. Retail only.
            if (Profile.UsesCashSessionGate && _cashSessionGateInitialized) _ = EnforceCashSessionGateAsync();

            // A super admin's own firm change is remembered for this device + user.
            if (_firmMemoryReady && !string.IsNullOrEmpty(value.Id))
                _firmSelection.Remember(FirmSelectionScreens.SaleInvoice, FirmOptionKeys.Store(value.Id));
        }
    }

    /// <summary>Loads the selectable locations (stores / the warehouse) from the profile's location source.</summary>
    private async Task LoadLocationsAsync()
    {
        var locations = await Profile.Location.LoadAsync();
        Stores = new ObservableCollection<Store>(locations.Items);
        SelectedStore = locations.Selected;
        StoreComboEnabled = locations.Editable;
        _firmMemoryReady  = locations.FirmMemoryEnabled;
        if (locations.OfflineStatus != null) SetStatus(locations.OfflineStatus);
    }

    // ═══════════════════════════════════════════════════════════════
    // DAILY CASH-SESSION GATE
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Raised when the selected store cannot bill yet — no cash session opened
    /// today, or a stale session from an earlier day is still open. The view
    /// shows the message and navigates away (the invoice never opens).
    /// </summary>
    public event Action<string>? CashSessionGateBlocked;

    /// <summary>
    /// Checks the selected store's active cash session against the daily gate.
    /// Returns true when billing is allowed. On block, raises
    /// <see cref="CashSessionGateBlocked"/> with a user-facing message.
    /// A transport error is not treated as a block (billing must not brick on a
    /// network blip) but leaves the gate un-satisfied so save re-checks.
    /// </summary>
    private async Task<bool> EnforceCashSessionGateAsync()
    {
        _cashSessionGateOk = false;
        _cashSessionGateInitialized = true;

        var storeId = SelectedStore?.Id;
        if (string.IsNullOrEmpty(storeId))
        {
            CashSessionGateBlocked?.Invoke("Select a store before creating a Sale Invoice.");
            return false;
        }

        CashSession? active;
        try
        {
            active = await _cashSessionService.GetActiveAsync(storeId);
        }
        catch
        {
            // Could not reach the API — allow the form to open; SaveCore re-checks.
            _cashSessionGateOk = true;
            return true;
        }

        var result = CashSessionGate.Evaluate(active, SelectedStore?.Name ?? string.Empty);
        _cashSessionGateOk = result.Allowed;
        if (!result.Allowed) CashSessionGateBlocked?.Invoke(result.Message);
        return result.Allowed;
    }

    // ═══════════════════════════════════════════════════════════════
    // SALESMAN (optional — store-scoped, drives incentive)
    // ═══════════════════════════════════════════════════════════════

    // Resolve the typed code to a staff member within the current store scope so
    // the operator sees who they credited. Clears silently when blank; shows a
    // hint when the code doesn't match. The server re-resolves authoritatively.
    [RelayCommand]
    public async Task ResolveSalesmanAsync()
    {
        var code = SalesmanCode?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(code))
        {
            _salesmanId  = null;
            SalesmanName = string.Empty;
            return;
        }

        try
        {
            var result = await Api.LookupSalesmanAsync(code, Profile.Location.ScopeStoreId(SelectedStore?.Id));
            if (result != null)
            {
                _salesmanId  = result.Id;
                SalesmanName = result.Name;
            }
            else
            {
                _salesmanId  = null;
                SalesmanName = "⚠ Not found";
            }
        }
        catch
        {
            // Offline / error — keep the code, drop the resolved ref (server resolves on save).
            _salesmanId  = null;
            SalesmanName = string.Empty;
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // BARCODE / PRODUCT SEARCH  (store-scoped)
    // ═══════════════════════════════════════════════════════════════

    // Called from code-behind on Enter key in BarcodeBox
    [RelayCommand]
    public async Task SearchProductAsync()
    {
        var query = ProductSearch?.Trim();
        if (string.IsNullOrEmpty(query)) return;

        if (!await EnsureLocationAsync()) return;

        // Dropdown already open: pick first result (ranked exact-barcode first) and add
        if (IsSearchDropdownOpen && ProductSearchResults.Count > 0)
        {
            SelectSearchResult(ProductSearchResults[0]);
            return;
        }

        SetBusy(true, "Searching…");
        try
        {
            // 1. Exact barcode always wins, in both modes — a typed or scanned code never lands on a fuzzy hit.
            var lookup = await Profile.Location.FindByBarcodeAsync(SelectedStore!.Id, query);

            // 2. No exact barcode: search. "Full Search" = name / partial across fields;
            //    unticked = code lookup, i.e. only products whose barcode starts with what was typed.
            if (lookup?.Product == null)
            {
                var found = await Profile.Location.SearchAsync(SelectedStore.Id, query, SaleBillingModes.SearchResultLimit);
                var results = ProductScanResolver.RankByQuery(found, query, r => r.Product?.Barcode, r => r.Product?.Name);
                if (!IsFullSearch)
                    results = results.Where(r => ProductScanResolver.BarcodeStartsWith(r.Product?.Barcode, query)).ToList();

                if (results.Count > 1)
                {
                    // Multiple matches — show dropdown for user to pick
                    ProductSearchResults.Clear();
                    foreach (var r in results) ProductSearchResults.Add(r);
                    IsSearchDropdownOpen = true;
                    return;
                }
                lookup = results.FirstOrDefault();
            }

            if (lookup?.Product == null)
            {
                SetStatus(Profile.ProductNotFoundMessage);
                ProductNotFound?.Invoke("Product not found");
                return;
            }

            // Single match — map then open batch selector
            BeginAddFromLookup(lookup, fromScan: false);
        }
        catch (Exception ex)
        {
            SetStatus($"Search error: {ex.Message}");
        }
        finally { SetBusy(false, string.Empty); }
    }

    /// <summary>
    /// Billing needs a resolved location (the user's store, or Warehouse Selling's single warehouse).
    /// When it is missing — e.g. the warehouse call failed at start-up — try to load it again before
    /// giving up, so the operator never has to leave the screen. False = still unresolved (status set).
    /// </summary>
    private async Task<bool> EnsureLocationAsync()
    {
        if (!string.IsNullOrEmpty(SelectedStore?.Id)) return true;
        if (Profile.IsWarehouse)
        {
            try { await LoadLocationsAsync(); }
            catch (Exception ex) { SetStatus($"{Profile.NoLocationMessage} ({ex.Message})"); return false; }
            if (!string.IsNullOrEmpty(SelectedStore?.Id)) return true;
        }
        SetStatus(Profile.NoLocationMessage);
        return false;
    }

    /// <summary>
    /// Starts adding a resolved product: blocks an out-of-stock one with a clear message, increments the
    /// existing grid line on a repeated scan, otherwise opens the batch selector.
    /// </summary>
    private void BeginAddFromLookup(StoreProductLookup lookup, bool fromScan)
    {
        var product = lookup.Product!;
        if (lookup.AvailableQty <= 0)
        {
            var message = string.Format(
                Profile.IsWarehouse ? SaleBillingModes.WarehouseOutOfStock : SaleBillingModes.RetailOutOfStock, product.Name);
            SetStatus(message);
            ProductNotFound?.Invoke(message);
            return;
        }

        if (fromScan && TryIncrementExistingLine(product.Id)) return;

        MapLookupToEntryRow(lookup);
        RequestBatchSelect();
    }

    /// <summary>
    /// A repeated scan of a product that is already on the bill (exactly one line) adds one more to that
    /// line, capped at the stock it was added against — no second batch dialog per beep.
    /// </summary>
    private bool TryIncrementExistingLine(string productId)
    {
        var lines = InvoiceItems.Where(i => i.ProductId == productId).ToList();
        if (lines.Count != 1) return false;

        var line = lines[0];
        var newQty = line.Qty + 1;
        if (newQty > line.AvailableQty)
        {
            SetStatus($"Total qty {newQty} exceeds available {line.AvailableQty}.");
            FocusBarcodeRequested?.Invoke();
            return true;
        }

        UpdateExistingItem(line, newQty);
        RecalculateTotals();
        ResetEntryFields();
        SetStatus(string.Empty);
        FocusBarcodeRequested?.Invoke();
        return true;
    }

    private void MapLookupToEntryRow(StoreProductLookup lookup)
    {
        var product = lookup.Product!;
        var pricing  = lookup.Pricing;

        _currentProductId    = product.Id;
        _currentProductName  = product.Name;
        _currentProductUnit  = product.Unit;
        _currentAvailableQty = lookup.AvailableQty;
        _currentMrp          = pricing?.Mrp ?? 0;
        _currentWholesaleRate = pricing?.WholesaleRate ?? 0;

        EntryGstPercent = product.GstPercent;
        // Retail billing → retail rate; Warehouse Selling → wholesale rate. No fallback between them.
        EntryRateWithGst = Profile.PickRate(pricing?.RetailRate ?? 0, pricing?.WholesaleRate ?? 0);

        // Rate entered by user IS the taxable selling price — no pre-applied discount
        EntryDiscountPercent = 0;
        EntryDiscountAmount  = 0;
        EntryQty    = 1;
        EntryFreeQty = 0;

        SelectedProductDisplay = $"{product.Name}  [{product.Unit}]  Avail: {lookup.AvailableQty}";
        SetStatus(string.Empty);
    }

    // ═══════════════════════════════════════════════════════════════
    // ENTRY ROW — discount sync
    // ═══════════════════════════════════════════════════════════════

    partial void OnEntryDiscountPercentChanged(decimal value)
    {
        // A discount outside 0-100 % would make the line (and bill) total negative.
        if (value > 100m || value < 0m)
        {
            SetStatus("Discount % must be between 0 and 100.");
            EntryDiscountPercent = value > 100m ? 100m : 0m;   // re-enters with a valid value
            return;
        }
        if (EntryRateWithGst > 0)
            EntryDiscountAmount = Math.Round(EntryRateWithGst * value / 100m, 2);
    }

    partial void OnEntryDiscountAmountChanged(decimal value)
    {
        if (value < 0m || (EntryRateWithGst > 0 && value > EntryRateWithGst))
        {
            SetStatus("Discount cannot be negative or more than the rate.");
            EntryDiscountAmount = value < 0m ? 0m : EntryRateWithGst;   // re-enters with a valid value
            return;
        }
        if (EntryRateWithGst > 0)
            EntryDiscountPercent = Math.Round(value / EntryRateWithGst * 100m, 4);
    }

    // ── Barcode reader: direct add, no dropdown ─────────────────────
    private bool _scanInProgress;

    /// <summary>A reader burst started in the scan box — stop the type-ahead dropdown.</summary>
    public void BeginBarcodeScan()
    {
        _scanInProgress = true;
        _searchDebounce.Stop();
        _searchCts?.Cancel();
        ProductSearchResults.Clear();
        IsSearchDropdownOpen = false;
    }

    /// <summary>
    /// The reader finished a code: exact-barcode lookup and add straight away (no Enter, no
    /// dropdown). Falls back to the normal search when the code is not a barcode in this store.
    /// </summary>
    public async Task AddScannedBarcodeAsync(string code)
    {
        _searchDebounce.Stop();
        ProductSearchResults.Clear();
        IsSearchDropdownOpen = false;
        try
        {
            if (!await EnsureLocationAsync()) return;

            SetBusy(true, "Adding…");
            StoreProductLookup? lookup;
            try { lookup = await Profile.Location.FindByBarcodeAsync(SelectedStore!.Id, code); }
            finally { SetBusy(false, string.Empty); }

            if (lookup?.Product != null)
            {
                BeginAddFromLookup(lookup, fromScan: true);
                return;
            }
        }
        catch (Exception ex)
        {
            SetStatus($"Search error: {ex.Message}");
            return;
        }
        finally { _scanInProgress = false; }

        await SearchProductAsync(); // not an exact barcode — same as pressing Enter
    }

    partial void OnProductSearchChanged(string value)
    {
        _searchDebounce.Stop();
        if (_scanInProgress) return; // reader burst — the scan adds directly, no dropdown
        if ((value?.Trim().Length ?? 0) < 2)
        {
            _searchCts?.Cancel();
            ProductSearchResults.Clear();
            IsSearchDropdownOpen = false;
            return;
        }
        // Restart the debounce — only the final keystroke in a burst hits the API.
        _searchDebounce.Start();
    }

    partial void OnIsFullSearchChanged(bool value)
    {
        ProductSearchResults.Clear();
        IsSearchDropdownOpen = false;
    }

    private async Task LiveSearchAsync(string query)
    {
        if (string.IsNullOrEmpty(SelectedStore?.Id)) return;

        // Cancel any in-flight search — its result is already stale.
        _searchCts?.Cancel();
        var cts = new CancellationTokenSource();
        _searchCts = cts;

        try
        {
            var found = await Profile.Location.SearchAsync(SelectedStore.Id, query, SaleBillingModes.SearchResultLimit, cts.Token);
            if (cts.IsCancellationRequested) return;
            // Exact barcode first, then prefixes — so Enter on the top row is the product that was typed.
            var results = ProductScanResolver.RankByQuery(found, query, r => r.Product?.Barcode, r => r.Product?.Name);
            if (ProductSearch?.Trim() == query.Trim())
            {
                ProductSearchResults.Clear();
                foreach (var r in results) ProductSearchResults.Add(r);
                IsSearchDropdownOpen = ProductSearchResults.Count > 0;

                // Warm the batch list for the top hit (the one Enter selects) so
                // the batch dialog opens without an extra round-trip.
                var topId = ProductSearchResults.FirstOrDefault()?.Product?.Id;
                if (!string.IsNullOrEmpty(topId)) PrefetchBatches(topId);
            }
        }
        catch (OperationCanceledException) { /* superseded by a newer keystroke */ }
        catch { }
    }

    /// <summary>Kick off a background batch fetch and cache the in-flight task.</summary>
    private void PrefetchBatches(string productId)
    {
        string? storeId = Profile.Location.ScopeStoreId(SelectedStore?.Id);   // null = warehouse batches
        string  key     = $"{productId}|{storeId}";
        if (_batchPrefetchKey == key && _batchPrefetchTask != null) return; // already warming
        _batchPrefetchKey  = key;
        _batchPrefetchTask = _productService.GetProductBatchesAsync(productId, storeId);
    }

    /// <summary>
    /// Batches for a product — reuses the prefetch warmed during search when it
    /// matches, otherwise fetches fresh. Called by the view before showing the
    /// batch dialog so it opens instantly.
    /// </summary>
    public Task<List<InventoryBatch>> FetchBatchesAsync(string productId, string? storeId)
    {
        string key = $"{productId}|{storeId}";
        if (_batchPrefetchKey == key && _batchPrefetchTask != null)
            return _batchPrefetchTask;
        return _productService.GetProductBatchesAsync(productId, storeId);
    }

    [RelayCommand]
    public void SelectSearchResult(StoreProductLookup lookup)
    {
        ProductSearchResults.Clear();
        IsSearchDropdownOpen = false;
        if (lookup.Product == null) return;
        BeginAddFromLookup(lookup, fromScan: false);
    }

    partial void OnCustomerMobileChanged(string value)
    {
        // Strip non-digits (handles paste) and clamp to 10
        var digits = new string(value.Where(char.IsDigit).Take(10).ToArray());
        if (digits != value) { CustomerMobile = digits; return; }
        if (value.Length == 10)
            _ = LookupCustomerByMobileAsync(value);
    }

    // Auto-fill the customer block from the most recent real customer on file for
    // this mobile number. Skips "Walk-in"/blank placeholder bills (server also
    // filters them). No match → leave the fields for the operator to type.
    private async Task LookupCustomerByMobileAsync(string mobile)
    {
        var match = await Api.LookupCustomerByMobileAsync(mobile);

        // Mobile changed while the request was in flight → result is stale.
        if (match == null || CustomerMobile != mobile) return;

        var name = match.Name?.Trim() ?? string.Empty;
        if (name.Length == 0 || string.Equals(name, "Walk-in", StringComparison.OrdinalIgnoreCase))
            return;

        // Only fill blank fields — never clobber what the operator already typed.
        if (string.IsNullOrWhiteSpace(CustomerEnglishName)) CustomerEnglishName = name;
        if (string.IsNullOrWhiteSpace(CustomerAddress) && !string.IsNullOrWhiteSpace(match.Address))
            CustomerAddress = match.Address.Trim();
        if (string.IsNullOrWhiteSpace(CustomerGstin) && !string.IsNullOrWhiteSpace(match.Gstin))
            CustomerGstin = match.Gstin.Trim();
    }

    partial void OnReceivedAmountChanged(decimal value)
    {
        if (_syncingReceived) return;

        // Warehouse Selling: the typed deposit may exceed the bill (the excess is change to return),
        // so only a negative deposit is corrected. It drives the Payment & Save dialog (see CurrentTenderPrefill).
        if (Profile.DepositDrivesPayment)
        {
            _depositEdited = true;
            if (value < 0)
            {
                _syncingReceived = true;
                ReceivedAmount = 0;
                _syncingReceived = false;
            }
            RefreshDepositPanel();
            return;
        }

        // Jama Rakkam cannot exceed the bill total, and cannot be negative.
        if (value > GrandTotal)
        {
            _syncingReceived = true;
            ReceivedAmount = GrandTotal;   // clamp to bill max; setter re-enters
            _syncingReceived = false;
            return;
        }
        if (value < 0)
        {
            _syncingReceived = true;
            ReceivedAmount = 0;
            _syncingReceived = false;
            return;
        }

        ReturnAmount = Math.Max(0, GrandTotal - value);   // outstanding balance
        OnPropertyChanged(nameof(PendingAmount));
    }

    partial void OnLineDiscountPercentChanged(decimal value)
    {
        if (_syncingLineDiscount) return;
        if (value > 100m || value < 0m)
        {
            SetStatus("Discount % must be between 0 and 100.");
            LineDiscountPercent = value > 100m ? 100m : 0m;   // re-enters with a valid value
            return;
        }
        _syncingLineDiscount = true;
        decimal subTotal = InvoiceItems.Sum(i => i.TotalAmount);
        LineDiscountAmount = subTotal > 0 ? Math.Round(subTotal * value / 100m, 2) : 0;
        _syncingLineDiscount = false;
        if (InvoiceItems.Count > 0) RecalculateTotals();
    }

    partial void OnLineDiscountAmountChanged(decimal value)
    {
        if (_syncingLineDiscount) return;
        decimal maxDiscount = InvoiceItems.Sum(i => i.TotalAmount);
        if (value < 0m || value > maxDiscount)
        {
            SetStatus("Discount cannot be negative or more than the bill amount.");
            LineDiscountAmount = value < 0m ? 0m : maxDiscount;   // re-enters with a valid value
            return;
        }
        _syncingLineDiscount = true;
        decimal subTotal = InvoiceItems.Sum(i => i.TotalAmount);
        LineDiscountPercent = subTotal > 0 ? Math.Round(value / subTotal * 100m, 2) : 0;
        _syncingLineDiscount = false;
        if (InvoiceItems.Count > 0) RecalculateTotals();
    }

    partial void OnFreightChargesChanged(decimal value)
    {
        if (InvoiceItems.Count > 0) RecalculateTotals();
    }

    // ═══════════════════════════════════════════════════════════════
    // BATCH SELECTION
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Fire the batch-select event. Code-behind shows the dialog and calls back.
    /// Called after MapLookupToEntryRow() sets _currentProductId etc.
    /// </summary>
    private void RequestBatchSelect()
    {
        if (BatchSelectRequested == null)
        {
            // No subscriber (tests / non-UI context) — fall back to FIFO
            AddProductFifo();
            return;
        }

        string? storeId = Profile.Location.ScopeStoreId(SelectedStore?.Id);   // null = warehouse batches
        BatchSelectRequested.Invoke(_currentProductId, _currentProductName, storeId, IsWholesale);
    }

    /// <summary>Called by code-behind when user picks a specific batch in the dialog.</summary>
    public void AddProductWithBatch(InventoryBatch batch)
    {
        _currentBatchId       = batch.Id;
        _currentPurchaseRate  = batch.PurchaseRate;
        _currentWholesaleRate = batch.WholesaleRate;

        // Selected batch is the source of truth — load its values directly, no
        // fallback. MRP and selling rate are whatever the chosen batch carries.
        // Retail billing → retail rate. Warehouse Selling → wholesale rate.
        _currentMrp      = batch.Mrp;
        EntryRateWithGst = Profile.PickRate(batch.RetailRate, batch.WholesaleRate);

        // Clamp available qty to what the batch actually holds
        _currentAvailableQty = batch.RemainingQty;
        SelectedProductDisplay = $"{_currentProductName}  [{_currentProductUnit}]  Batch: {batch.BatchDateDisplay}  Avail: {batch.RemainingQty}";

        AddProduct();
    }

    /// <summary>Called by code-behind when user presses F4/Esc (server FIFO).</summary>
    public void AddProductFifo()
    {
        _currentBatchId       = null;
        _currentPurchaseRate  = 0;
        _currentWholesaleRate = 0;
        AddProduct();
    }

    // ═══════════════════════════════════════════════════════════════
    // ADD PRODUCT TO GRID
    // ═══════════════════════════════════════════════════════════════

    [RelayCommand]
    public void AddProduct()
    {
        if (string.IsNullOrEmpty(_currentProductId))
        {
            SetStatus("Scan or search a product first.");
            return;
        }
        if (EntryQty <= 0)
        {
            SetStatus("Qty must be greater than 0.");
            return;
        }
        // Warehouse Selling: a product without a wholesale rate cannot be sold until a rate is typed.
        if (Profile.RejectZeroRate && EntryRateWithGst <= 0)
        {
            SetStatus(SaleBillingModes.WholesaleRateMissing);
            return;
        }
        if (EntryQty > _currentAvailableQty)
        {
            SetStatus($"Insufficient stock. Only {_currentAvailableQty} available.");
            return;
        }
        if (EntryDiscountPercent < 0m || EntryDiscountPercent > 100m)
        {
            SetStatus("Discount % must be between 0 and 100.");
            return;
        }

        // Merge into existing row only when same product AND same batch (or both FIFO)
        var existing = InvoiceItems.FirstOrDefault(i =>
            i.ProductId == _currentProductId &&
            i.BatchId   == _currentBatchId);

        if (existing != null)
        {
            decimal newQty = existing.Qty + EntryQty;
            if (newQty > _currentAvailableQty)
            {
                SetStatus($"Total qty {newQty} exceeds available {_currentAvailableQty}.");
                return;
            }
            UpdateExistingItem(existing, newQty);
        }
        else
        {
            InvoiceItems.Add(BuildNewItem());
        }

        RecalculateTotals();
        ResetEntryFields();
        SetStatus(string.Empty);
        FocusBarcodeRequested?.Invoke();
    }

    private SaleInvoiceItem BuildNewItem()
    {
        decimal gstFactor = 1m + EntryGstPercent / 100m;

        // EntryRateWithGst is the GST-inclusive selling rate (retail/wholesale price).
        // Taxable (pre-GST) base is derived by dividing out the GST factor.
        decimal inclRate       = EntryRateWithGst;
        decimal taxableRate    = gstFactor > 0 ? Math.Round(inclRate / gstFactor, 4) : inclRate;

        // Discount is applied on the GST-inclusive rate; effective rates after discount
        decimal discAmtPerUnit = Math.Round(inclRate * EntryDiscountPercent / 100m, 4);
        decimal effRateWithGst = Math.Round(inclRate - discAmtPerUnit, 2);
        decimal effTaxable     = gstFactor > 0 ? (inclRate - discAmtPerUnit) / gstFactor : (inclRate - discAmtPerUnit);

        decimal totalTaxable   = Math.Round(effTaxable * EntryQty, 2);
        decimal gstAmount      = Math.Round(totalTaxable * EntryGstPercent / 100m, 2);
        decimal totalAmount    = Math.Round((inclRate - discAmtPerUnit) * EntryQty, 2);
        decimal discAmt        = Math.Round(discAmtPerUnit * EntryQty, 2);

        // Disc% column = how much off MRP the customer pays (informational)
        decimal mrpDiscPct = _currentMrp > 0
            ? Math.Round((_currentMrp - effRateWithGst) / _currentMrp * 100m, 2) : 0;

        return new SaleInvoiceItem
        {
            No                 = InvoiceItems.Count + 1,
            ProductId          = _currentProductId,
            BatchId            = _currentBatchId,
            PurchaseRate       = _currentPurchaseRate,
            WholesaleRate      = _currentWholesaleRate,
            ProductName        = _currentProductName,
            Unit               = _currentProductUnit,
            Qty                = EntryQty,
            FreeQty            = EntryFreeQty,
            AvailableQty       = _currentAvailableQty,
            Mrp                = _currentMrp,
            DiscountPercent    = EntryDiscountPercent,
            DiscountAmount     = discAmt,
            MrpDiscountPercent = mrpDiscPct,
            MrpDiscountAmount  = Math.Round((_currentMrp - effRateWithGst) * EntryQty, 2),
            TaxableRate        = taxableRate,
            GstPercent         = EntryGstPercent,
            RateWithGst        = effRateWithGst,
            TotalTaxable       = totalTaxable,
            TotalMrp           = Math.Round(_currentMrp * EntryQty, 2),
            TotalAmount        = totalAmount,
            GstAmount          = gstAmount,
            CgstAmount         = Math.Round(gstAmount / 2m, 2),
            SgstAmount         = Math.Round(gstAmount / 2m, 2),
        };
    }

    private static void UpdateExistingItem(SaleInvoiceItem item, decimal newQty)
    {
        item.Qty = newQty;
        decimal gstFactor      = 1m + item.GstPercent / 100m;
        // TaxableRate is the pre-GST base; reconstruct the GST-inclusive rate.
        decimal inclRate       = Math.Round(item.TaxableRate * gstFactor, 4);
        decimal discAmtPerUnit = Math.Round(inclRate * item.DiscountPercent / 100m, 4);
        decimal effRateWithGst = Math.Round(inclRate - discAmtPerUnit, 2);
        decimal effTaxable     = gstFactor > 0 ? (inclRate - discAmtPerUnit) / gstFactor : (inclRate - discAmtPerUnit);

        item.TotalTaxable       = Math.Round(effTaxable * newQty, 2);
        item.TotalMrp           = Math.Round(item.Mrp * newQty, 2);
        item.GstAmount          = Math.Round(item.TotalTaxable * item.GstPercent / 100m, 2);
        item.CgstAmount         = Math.Round(item.GstAmount / 2m, 2);
        item.SgstAmount         = Math.Round(item.GstAmount / 2m, 2);
        item.TotalAmount        = Math.Round((inclRate - discAmtPerUnit) * newQty, 2);
        item.DiscountAmount     = Math.Round(discAmtPerUnit * newQty, 2);
        item.RateWithGst        = effRateWithGst;
        item.MrpDiscountPercent = item.Mrp > 0
            ? Math.Round((item.Mrp - effRateWithGst) / item.Mrp * 100m, 2) : 0;
        item.MrpDiscountAmount  = Math.Round((item.Mrp - effRateWithGst) * newQty, 2);
    }

    // ═══════════════════════════════════════════════════════════════
    // REMOVE ITEM
    // ═══════════════════════════════════════════════════════════════

    [RelayCommand]
    public void RemoveItem(SaleInvoiceItem item)
    {
        InvoiceItems.Remove(item);
        RenumberItems();
        RecalculateTotals();
    }

    private void RenumberItems()
    {
        for (int i = 0; i < InvoiceItems.Count; i++)
            InvoiceItems[i].No = i + 1;
    }

    // ═══════════════════════════════════════════════════════════════
    // EDIT SELECTED ITEM (Qty / Rate)
    // ═══════════════════════════════════════════════════════════════

    public event Action? FocusBarcodeRequested;
    /// <summary>Raised when a barcode/search yields no product, so the view can flag the input.</summary>
    public event Action<string>? ProductNotFound;
    public event Action? FocusQtyRequested;
    public event Action? FocusRateRequested;
    public event Action<SalesPrintData>? PrintRequested;

    /// <summary>Raised when a customer rule fails (Warehouse Selling) so the view focuses the offending field.</summary>
    public event Action<CustomerField>? FocusCustomerRequested;
    public event Func<decimal, bool, PaymentSplitResult?>? ShowPaymentSplitDialog;

    /// <summary>
    /// Raised when a product has been resolved and a batch must be chosen.
    /// Args: (productId, productName, storeId-or-null-for-wholesale, isWholesale)
    /// Handler should call AddProductWithBatch(batch) or AddProductFifo().
    /// </summary>
    public event Action<string, string, string?, bool>? BatchSelectRequested;

    [RelayCommand]
    public void EditSelectedQty()
    {
        SelectedInvoiceItem ??= InvoiceItems.LastOrDefault();   // keyboard "*" with no row picked → the last line
        if (SelectedInvoiceItem == null) return;
        LoadItemIntoEntry(SelectedInvoiceItem);
        InvoiceItems.Remove(SelectedInvoiceItem);
        SelectedInvoiceItem = null;
        RenumberItems();
        RecalculateTotals();
        FocusQtyRequested?.Invoke();
    }

    [RelayCommand]
    public void EditSelectedRate()
    {
        SelectedInvoiceItem ??= InvoiceItems.LastOrDefault();   // keyboard "+" with no row picked → the last line
        if (SelectedInvoiceItem == null) return;
        LoadItemIntoEntry(SelectedInvoiceItem);
        InvoiceItems.Remove(SelectedInvoiceItem);
        SelectedInvoiceItem = null;
        RenumberItems();
        RecalculateTotals();
        FocusRateRequested?.Invoke();
    }

    [RelayCommand]
    public void RemoveSelectedItem()
    {
        if (SelectedInvoiceItem != null)
            RemoveItem(SelectedInvoiceItem);
    }

    private void LoadItemIntoEntry(SaleInvoiceItem item)
    {
        _currentProductId     = item.ProductId;
        _currentBatchId       = item.BatchId;
        _currentPurchaseRate  = item.PurchaseRate;
        _currentWholesaleRate = item.WholesaleRate;
        _currentProductName   = item.ProductName;
        _currentProductUnit   = item.Unit;
        // item.AvailableQty already holds the full stock seen when the row was added; adding the
        // row qty on top inflated it on every edit and let qty above stock through (DSK-03).
        _currentAvailableQty  = item.AvailableQty;
        _currentMrp           = item.Mrp;
        EntryGstPercent       = item.GstPercent;
        // Restore the GST-inclusive rate: RateWithGst is post-discount, so add the
        // per-unit discount back to recover the original entered rate.
        decimal perUnitDisc   = item.Qty > 0 ? item.DiscountAmount / item.Qty : 0;
        EntryRateWithGst      = Math.Round(item.RateWithGst + perUnitDisc, 2);
        EntryDiscountPercent  = item.DiscountPercent;
        EntryDiscountAmount   = Math.Round(EntryRateWithGst * item.DiscountPercent / 100m, 2);
        EntryQty              = item.Qty;
        EntryFreeQty          = item.FreeQty;
        SelectedProductDisplay = $"{item.ProductName}  [{item.Unit}]  Avail: {_currentAvailableQty}";
        SetStatus(string.Empty);
    }

    // ═══════════════════════════════════════════════════════════════
    // TOTALS
    // ═══════════════════════════════════════════════════════════════

    private void RecalculateTotals()
    {
        decimal qty        = InvoiceItems.Sum(i => i.Qty);
        decimal mrpSum     = InvoiceItems.Sum(i => i.TotalMrp);
        decimal taxable    = InvoiceItems.Sum(i => i.TotalTaxable);
        decimal gstSum     = InvoiceItems.Sum(i => i.GstAmount);
        decimal subTotal   = InvoiceItems.Sum(i => i.TotalAmount);

        decimal lineDiscAmt = LineDiscountAmount;

        // Total Discount = (MRP total − selling total) + line discount
        decimal mrpDiscount   = mrpSum - subTotal;
        decimal afterLineDisc = subTotal - lineDiscAmt;
        decimal beforeRound   = afterLineDisc + FreightCharges;
        decimal rounded       = Math.Round(beforeRound);
        decimal roundOff      = Math.Round(rounded - beforeRound, 2);

        TotalQty      = qty;
        TotalMrp      = mrpSum;
        TaxableAmount = Math.Round(taxable, 2);   // sum of pre-GST base × qty per row
        Cgst          = Math.Round(gstSum / 2m, 2);
        Sgst          = Math.Round(gstSum / 2m, 2);
        TotalDiscount = Math.Round(mrpDiscount + lineDiscAmt, 2);
        RoundOff      = roundOff;
        GrandTotal    = rounded;

        // Jama Rakkam defaults to the full bill (its max); user may reduce manually.
        // A changed bill resets any typed deposit back to the default (as before).
        _depositEdited   = false;
        _syncingReceived = true;
        ReceivedAmount   = Profile.DepositDrivesPayment && IsCreditLikeBill ? 0m : rounded;
        _syncingReceived = false;
        ReturnAmount     = 0;
        OnPropertyChanged(nameof(PendingAmount));
    }

    // ═══════════════════════════════════════════════════════════════
    // SAVE
    // ═══════════════════════════════════════════════════════════════

    [RelayCommand]
    public async Task SaveAndPrintAsync()
    {
        if (IsExclusiveRunning) return;   // a save is in flight: don't open a second payment dialog
        if (InvoiceItems.Count == 0) { MessageBox.Show("Add at least one product before saving.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
        // Estimate = quotation only: no payment, no inventory, no profit. Skip the
        // payment dialog entirely and save straight away.
        if (GrandTotal < 0m)
        {
            MessageBox.Show("The bill total cannot be negative. Reduce the discount.", "Validation",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (BillType == "Estimate") { await SaveCoreAsync(triggerPrint: true); return; }
        var result = ShowPaymentSplitDialog?.Invoke(GrandTotal, true);
        if (result == null) return;
        await SaveCoreAsync(triggerPrint: true, paymentResult: result);
    }

    [RelayCommand]
    public async Task SaveAsync()
    {
        if (IsExclusiveRunning) return;   // a save is in flight: don't open a second payment dialog
        if (InvoiceItems.Count == 0) { MessageBox.Show("Add at least one product before saving.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
        // Estimate = quotation only: no payment, no inventory, no profit. Skip the
        // payment dialog entirely and save straight away.
        if (GrandTotal < 0m)
        {
            MessageBox.Show("The bill total cannot be negative. Reduce the discount.", "Validation",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (BillType == "Estimate") { await SaveCoreAsync(triggerPrint: false); return; }
        var result = ShowPaymentSplitDialog?.Invoke(GrandTotal, false);
        if (result == null) return;
        await SaveCoreAsync(triggerPrint: false, paymentResult: result);
    }

    // Hold the current bill as a draft — NO inventory or money movement.
    // It just parks the bill; viewing it later lets the user save it for real.
    [RelayCommand]
    public async Task HoldBillAsync() => await SaveCoreAsync(asDraft: true);

    // True when the bill leaves money owed (credit tender or pending amount) but no
    // identifiable customer (name + mobile) is entered. B-09/B-26.
    private bool IsDueWithoutCustomer(PaymentSplitResult pay)
    {
        decimal paid = pay.CashAmount + pay.BankAmount;
        bool hasDue = pay.CreditAmount > 0m || GrandTotal - paid > 0.005m;
        if (!hasDue) return false;
        string name = (CustomerEnglishName ?? string.Empty).Trim();
        int digits = (CustomerMobile ?? string.Empty).Count(char.IsDigit);
        return name.Length == 0 || string.Equals(name, "Walk-in", StringComparison.OrdinalIgnoreCase) || digits < 10;
    }

    private Task SaveCoreAsync(bool triggerPrint = false, bool asDraft = false, PaymentSplitResult? paymentResult = null)
        => RunExclusiveAsync(() => PostSaleAsync(triggerPrint, asDraft, paymentResult));

    private async Task PostSaleAsync(bool triggerPrint, bool asDraft, PaymentSplitResult? paymentResult)
    {
        if (InvoiceItems.Count == 0)
        {
            MessageBox.Show("Add at least one product before saving.", "Validation",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!await EnsureLocationAsync())
        {
            MessageBox.Show(Profile.NoLocationMessage, "Validation",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // Warehouse Selling: real English customer name + valid mobile, and a rate on every line —
        // checked here, before the server call (held bills are exempt from the customer rules).
        if (Profile.RequiresNamedCustomer)
        {
            var rules = WarehouseSaleValidator.Validate(CustomerEnglishName, CustomerMobile, InvoiceItems, asDraft);
            if (!rules.Ok)
            {
                MessageBox.Show(rules.Message, "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                if (rules.Field != CustomerField.None) FocusCustomerRequested?.Invoke(rules.Field);
                return;
            }
        }

        // Unpaid balance (credit tender or an amount left pending) is a customer
        // receivable - it can only be collected later if we know who owes it.
        if (!asDraft && paymentResult != null && IsDueWithoutCustomer(paymentResult))
        {
            MessageBox.Show("This bill has an unpaid balance. Enter the customer's name and 10-digit mobile number so the due can be tracked and collected later.",
                "Customer required", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // Daily cash-session gate backstop — the session may have been closed, or
        // the day rolled over, while the invoice sat open.
        if (Profile.UsesCashSessionGate && !_cashSessionGateOk && !await EnforceCashSessionGateAsync())
            return;

        SetBusy(true, asDraft ? "Holding bill…" : "Saving invoice…");
        try
        {
            var request = BuildCreateRequest(paymentResult);
            request.Status = asDraft ? "draft" : "confirmed";

            // Editing a loaded held draft → update in place (same bill no).
            bool isEditingDraft = !string.IsNullOrEmpty(_loadedDraftId);
            var result = isEditingDraft
                ? await Api.UpdateWithPayloadAsync(_loadedDraftId!, request)
                : await Api.CreateWithPayloadAsync(request);

            if (result.Success)
            {
                var savedBillNo = result.Data?.BillNo ?? BillNo;
                LastBillAmount  = GrandTotal;

                // The firm actually billed from becomes this device's default (super admin).
                if (_firmMemoryReady && !string.IsNullOrEmpty(SelectedStore?.Id))
                    _firmSelection.Remember(FirmSelectionScreens.SaleInvoice, FirmOptionKeys.Store(SelectedStore.Id));

                // Draft = held bill: no print.
                SalesPrintData? printData = (triggerPrint && !asDraft) ? BuildPrintData(savedBillNo, paymentResult) : null;
                if (printData != null) printData.DocumentId = result.Data?.Id ?? string.Empty;

                SetStatus((isEditingDraft, asDraft) switch
                {
                    (true,  true)  => $"Held bill {savedBillNo} updated.",
                    (true,  false) => $"Held bill {savedBillNo} confirmed & saved.",
                    (false, true)  => $"Bill {savedBillNo} held (draft — no stock/payment posted).",
                    (false, false) => $"Invoice saved. Bill No: {savedBillNo}",
                });
                await ResetBillAsync();
                _ = LoadTodaySalesAsync();

                if (printData != null)
                    PrintRequested?.Invoke(printData);
            }
            else
            {
                SetError(result.Message);
            }
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
        finally { SetBusy(false, string.Empty); }
    }

    private SalesPrintData BuildPrintData(string billNo, PaymentSplitResult? paymentResult = null)
    {
        decimal paidTotal  = paymentResult != null ? paymentResult.CashAmount + paymentResult.BankAmount : ReceivedAmount;
        decimal returnAmt  = Math.Max(0, GrandTotal - paidTotal);
        // TotalDiscount (view-model) is mrpDiscount + lineDiscAmt (RecalculateTotals) —
        // split back into its two steps for the print model. Only shown when the MRP
        // markdown is genuinely positive — a mix of MRP-tracked and untracked items
        // can otherwise leave this negative, which is not a discount to print.
        decimal mrpDiscount = TotalDiscount - LineDiscountAmount;
        return new SalesPrintData
        {
            FirmName        = SelectedStore?.Name ?? "Perfect Wholesaler",   // warehouse mode: the warehouse name
            BillNo          = billNo,
            BillDate        = BillDate,
            BillType        = BillType,
            CustomerName    = CustomerEnglishName,
            CustomerAddress = CustomerAddress,
            CustomerMobile  = CustomerMobile,
            CustomerGstin   = CustomerGstin,
            Items           = InvoiceItems.ToList(),
            TaxableAmount   = TaxableAmount,
            Cgst            = Cgst,
            Sgst            = Sgst,
            MrpTotal        = mrpDiscount > 0 ? TotalMrp : 0,
            MrpDiscount     = mrpDiscount > 0 ? mrpDiscount : 0,
            TotalDiscount   = LineDiscountAmount,
            FreightCharges  = FreightCharges,
            RoundOff        = RoundOff,
            GrandTotal      = GrandTotal,
            ReceivedAmount  = paidTotal,
            ReturnAmount    = returnAmt,
            CashAmount      = paymentResult?.CashAmount ?? ReceivedAmount,
            BankAmount      = paymentResult?.BankAmount ?? 0m,
            Narration       = Narration,
            PrintCount      = paymentResult?.PrintCount ?? 1,
            Salesperson     = SalesmanName.StartsWith('⚠') ? string.Empty : SalesmanName,
            PoNumber        = RefBillNo,
            PaidAtBilling   = BillType == "Estimate" ? 0 : paidTotal,
        };
    }

    private CreateSaleRequest BuildCreateRequest(PaymentSplitResult? paymentResult = null)
    {
        decimal paidAmount;
        string  paymentMethod;
        var     paymentSplits = new List<SalePaymentSplit>();

        if (paymentResult != null)
        {
            paidAmount = paymentResult.CashAmount + paymentResult.BankAmount;

            // Build one leg per non-zero tender. Server enum allows cash|credit|upi
            // only — UPI is the desktop's bank tender.
            if (paymentResult.CashAmount > 0)
                paymentSplits.Add(new SalePaymentSplit { Method = "cash", Amount = paymentResult.CashAmount, AccountId = paymentResult.CashAccountId });
            if (paymentResult.BankAmount > 0)
                paymentSplits.Add(new SalePaymentSplit { Method = "upi", Amount = paymentResult.BankAmount, AccountId = paymentResult.BankAccountId });
            // Unpaid balance carried on the customer's account (no Cash & Bank leg).
            if (paymentResult.CreditAmount > 0)
                paymentSplits.Add(new SalePaymentSplit { Method = "credit", Amount = paymentResult.CreditAmount });

            // Primary method = first leg (mirrors server). Default cash when nothing paid.
            paymentMethod = paymentSplits.FirstOrDefault()?.Method ?? "cash";
        }
        else if (BillType == "Estimate")
        {
            // Estimate carries no payment (server also forces this).
            paidAmount    = 0m;
            paymentMethod = "cash";
        }
        else
        {
            paidAmount    = ReceivedAmount;
            paymentMethod = BillType.ToLower() switch { "credit" => "credit", "upi" => "upi", _ => "cash" };
        }

        decimal returnAmount = BillType == "Estimate" ? 0m : Math.Max(0, GrandTotal - paidAmount);
        decimal subTotal     = InvoiceItems.Sum(i => i.TotalAmount);
        decimal lineDiscAmt  = LineDiscountAmount;

        return new CreateSaleRequest
        {
            // Warehouse bills are company-level: no storeId / isWholesale / isOnline on the wire
            // (the server forces warehouseId, isWholesale and isOnline for /warehouse-sales).
            StoreId             = Profile.Location.ScopeStoreId(SelectedStore?.Id),
            Customer            = new SaleCustomerPayload
            {
                Name    = Profile.RequiresNamedCustomer ? WarehouseSaleValidator.NormalizeName(CustomerEnglishName) : CustomerEnglishName,
                Mobile  = Profile.RequiresNamedCustomer ? WarehouseSaleValidator.NormalizeMobile(CustomerMobile) : CustomerMobile,
                Address = CustomerAddress,
                Gstin   = CustomerGstin,
            },
            CustomerMarathiName = CustomerMarathiName,
            CustomerAadhar      = CustomerAadhar,
            DueDate             = DueDate?.ToString("yyyy-MM-dd"),
            IsCredit            = IsCredit || BillType == "Credit" || (paymentResult?.CreditAmount ?? 0m) > 0,
            RefBillPerson       = RefBillPerson,
            RefBillNo           = RefBillNo,
            Narration           = Narration,
            FreightCharges      = FreightCharges,
            BillDate            = BillDate.ToString("yyyy-MM-ddTHH:mm:ss"),
            BillType            = BillType == "Estimate" ? "estimate" : "invoice",
            IsWholesale         = Profile.IsWarehouse ? null : false,
            IsOnline            = Profile.IsWarehouse ? null : false,
            SalesmanId          = string.IsNullOrWhiteSpace(_salesmanId) ? null : _salesmanId,
            SalesmanCode        = SalesmanCode?.Trim() ?? string.Empty,
            PaymentMethod       = paymentMethod,
            PaidAmount          = paidAmount,
            PaymentSplits       = paymentSplits,
            ReturnAmount        = returnAmount,
            TotalMrp            = TotalMrp,
            Items = InvoiceItems.Select(item => new SaleItemPayload
            {
                ProductId       = item.ProductId,
                BatchId         = item.BatchId,          // null = server FIFO
                Qty             = item.Qty,
                FreeQty         = item.FreeQty,
                Rate            = item.TaxableRate,
                RetailRate      = item.RateWithGst,
                WholesaleRate   = item.WholesaleRate,
                PurchaseRate    = item.PurchaseRate,
                Mrp             = item.Mrp,
                ProductName     = item.ProductName,
                Unit            = item.Unit,
                GstPercent      = item.GstPercent,
                CessPercent     = 0,
                DiscountPercent = item.DiscountPercent,
                DiscountAmount  = item.DiscountAmount,
                TaxableAmount   = item.TotalTaxable,
                GstAmount       = item.GstAmount,
                CessAmount      = 0,
                TotalAmount     = item.TotalAmount,
            }).ToList(),
            Summary = new SaleSummaryPayload
            {
                Subtotal               = subTotal,
                TaxableAmount          = TaxableAmount,
                GstAmount              = Cgst + Sgst,
                CgstAmount             = Cgst,
                SgstAmount             = Sgst,
                CessAmount             = Cess,
                DiscountAmount         = InvoiceItems.Sum(i => i.DiscountAmount),
                OverallDiscountPercent = LineDiscountPercent,
                OverallDiscountAmount  = lineDiscAmt,
                TotalDiscountAmount    = TotalDiscount,
                RoundOff               = RoundOff,
                FinalAmount            = GrandTotal,
                GrandTotal             = GrandTotal,
            },
        };
    }

    // ═══════════════════════════════════════════════════════════════
    // RESET BILL
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// User-initiated Reset Bill button: asks before discarding a bill that already has
    /// lines. Internal callers (after save / hold) use <see cref="ResetBillAsync"/> directly.
    /// </summary>
    [RelayCommand]
    public async Task ConfirmResetBillAsync()
    {
        if (InvoiceItems.Count > 0)
        {
            var answer = MessageBox.Show(
                "Discard the current bill and clear all items?", "Reset Bill",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
            if (answer != MessageBoxResult.Yes) return;
        }
        await ResetBillAsync();
    }

    [RelayCommand]
    public async Task ResetBillAsync()
    {
        InvoiceItems.Clear();
        _loadedDraftId      = null;
        CustomerEnglishName = string.Empty;
        CustomerMarathiName = string.Empty;
        CustomerAddress     = string.Empty;
        CustomerMobile      = string.Empty;
        CustomerAadhar      = string.Empty;
        CustomerGstin       = string.Empty;
        RefBillPerson       = string.Empty;
        RefBillNo           = string.Empty;
        Narration           = string.Empty;
        SalesmanCode        = string.Empty;
        SalesmanName        = string.Empty;
        _salesmanId         = null;
        ReceivedAmount      = 0;
        ReturnAmount        = 0;
        LineDiscountPercent = 0;
        LineDiscountAmount  = 0;
        FreightCharges      = 0;
        IsCredit            = false;
        BillType            = "Cash";
        DueDate             = null;
        _selectedCustomerId = null;
        BillDate            = POS.Client.Helpers.IstDateTime.Instant;
        ResetEntryFields();
        RecalculateTotals();
        try
        {
            BillNo = await Api.GetNextBillNoAsync();
            if (string.IsNullOrEmpty(BillNo))
                BillNo = FallbackBillNo();
        }
        catch { BillNo = FallbackBillNo(); }
    }

    // ═══════════════════════════════════════════════════════════════
    // CUSTOMER COMMANDS
    // ═══════════════════════════════════════════════════════════════

    [RelayCommand]
    public void ClearCustomer()
    {
        CustomerEnglishName = string.Empty;
        CustomerMarathiName = string.Empty;
        CustomerAddress     = string.Empty;
        CustomerMobile      = string.Empty;
        CustomerAadhar      = string.Empty;
        CustomerGstin       = string.Empty;
        _selectedCustomerId = null;
    }

    [RelayCommand]
    public async Task SearchCustomerListAsync()
    {
        try
        {
            var results = await _customerService.SearchAsync(CustomerEnglishName);
            CustomerSuggestions.Clear();
            foreach (var c in results) CustomerSuggestions.Add(c);
        }
        catch (Exception)
        {
            // The server has no customer-list endpoint; never let a failed lookup crash the POS.
            CustomerSuggestions.Clear();
            MessageBox.Show("Customer list is not available. Type the customer's mobile number to auto-fill the details from the last bill.", "User List", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    [RelayCommand]
    public void SelectCustomer(Customer customer) => PopulateCustomer(customer);

    private void PopulateCustomer(Customer c)
    {
        _selectedCustomerId = c.Id;
        CustomerEnglishName = c.EnglishName;
        CustomerMarathiName = c.MarathiName;
        CustomerAddress     = c.Address;
        CustomerMobile      = c.Mobile;
        CustomerAadhar      = c.Aadhar;
        CustomerGstin       = c.Gstin;
        CustomerSuggestions.Clear();
    }

    // ═══════════════════════════════════════════════════════════════
    // BILL TYPE TOGGLE
    // ═══════════════════════════════════════════════════════════════

    [RelayCommand]
    public void ToggleBillType()
    {
        var idx = BillTypes.IndexOf(BillType);
        BillType = BillTypes[(idx + 1) % BillTypes.Count];
        IsCredit = BillType == "Credit";
    }

    // ═══════════════════════════════════════════════════════════════
    // PANEL TOGGLE
    // ═══════════════════════════════════════════════════════════════

    [RelayCommand]
    public void TogglePastBillsPanel() => IsPastBillsPanelVisible = !IsPastBillsPanelVisible;

    // ═══════════════════════════════════════════════════════════════
    // LOAD SAVED BILL (eye button in Today's Sales panel)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>Raised when a saved (non-hold) bill must open in the read-only viewer.</summary>
    public event Action<BillDetailDocument>? ViewBillRequested;

    [RelayCommand]
    public async Task LoadSaleAsync(SaleInvoice? sale)
    {
        if (sale == null || string.IsNullOrEmpty(sale.Id)) return;

        string doneStatus = string.Empty;
        SetBusy(true, "Loading bill…");
        try
        {
            var detail = await Api.GetDetailAsync(sale.Id);
            if (detail == null) { SetError("Bill not found."); return; }

            // Saved bills are view + print only: open the read-only viewer and leave
            // the editor untouched. Only held (draft) bills load into the form.
            if (!BillLifecycle.IsHold(detail.Status))
            {
                ViewBillRequested?.Invoke(SaleBillDetailMapper.From(detail, SelectedStore?.Name));
                doneStatus = $"Viewing saved bill {detail.BillNo} (read only).";
                return;
            }

            await ResetBillAsync();   // clear form first

            // ── Header ──
            CustomerEnglishName = detail.Customer?.Name    ?? string.Empty;
            CustomerAddress     = detail.Customer?.Address ?? string.Empty;
            CustomerMobile      = detail.Customer?.Mobile  ?? string.Empty;
            CustomerGstin       = detail.Customer?.Gstin   ?? string.Empty;
            CustomerMarathiName = detail.CustomerMarathiName;
            CustomerAadhar      = detail.CustomerAadhar;
            RefBillPerson       = detail.RefBillPerson;
            RefBillNo           = detail.RefBillNo;
            Narration           = detail.Narration;
            SalesmanCode        = detail.SalesmanCode;
            SalesmanName        = detail.SalesmanName;
            _salesmanId         = string.IsNullOrEmpty(detail.SalesmanId) ? null : detail.SalesmanId;
            IsCredit            = detail.IsCredit;
            BillDate            = detail.BillDate;
            FreightCharges      = detail.FreightCharges;
            BillType            = string.Equals(detail.BillType, "estimate", StringComparison.OrdinalIgnoreCase)
                ? "Estimate"
                : detail.PaymentMethod?.ToLowerInvariant() switch
                {
                    "credit" => "Credit",
                    "upi"    => "UPI",
                    _        => "Cash",
                };

            // ── Items ──
            InvoiceItems.Clear();
            foreach (var item in BuildItemsFromDetail(detail))
                InvoiceItems.Add(item);

            RecalculateTotals();

            // Restore saved values that recalculation defaults override.
            BillNo = detail.BillNo;
            // Warehouse Selling keeps the deposit at its bill default (a held bill has no payment yet,
            // and the stored return amount is the unpaid balance, not change).
            if (!Profile.DepositDrivesPayment)
            {
                _syncingReceived = true;
                ReceivedAmount = detail.PaidAmount;
                _syncingReceived = false;
                ReturnAmount = detail.ReturnAmount;
                OnPropertyChanged(nameof(PendingAmount));
            }

            // Held draft → editable in place (save/hold updates it).
            _loadedDraftId = detail.Id;

            SetStatus($"Editing held bill {detail.BillNo} — save/hold updates it.");
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, doneStatus); }
    }

    // Reprint a saved bill (printer button in Today's Sales panel).
    [RelayCommand]
    public async Task ReprintSaleAsync(SaleInvoice? sale)
    {
        if (sale == null || string.IsNullOrEmpty(sale.Id)) return;

        SetBusy(true, "Preparing print…");
        try
        {
            var detail = await Api.GetDetailAsync(sale.Id);
            if (detail == null) { SetError("Bill not found."); return; }
            PrintRequested?.Invoke(BuildPrintDataFromDetail(detail));
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    // Cancel a saved bill (trash button in Today's Sales panel).
    [RelayCommand]
    public async Task DeleteSaleAsync(SaleInvoice? sale)
    {
        if (sale == null || string.IsNullOrEmpty(sale.Id)) return;

        var confirm = MessageBox.Show(
            $"Cancel bill {sale.BillNo}? This reverses stock and ledger entries and cannot be undone.",
            "Cancel Sale", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes) return;

        SetBusy(true, "Cancelling bill…");
        try
        {
            var result = await Api.CancelAsync(sale.Id);
            if (result.Success)
            {
                SetStatus($"Bill {sale.BillNo} cancelled.");
                await LoadTodaySalesAsync();
            }
            else { SetError(result.Message); }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    private List<SaleInvoiceItem> BuildItemsFromDetail(SaleDetail detail) =>
        SaleReceiptBuilder.BuildItems(detail);

    private SalesPrintData BuildPrintDataFromDetail(SaleDetail detail) =>
        SaleReceiptBuilder.FromDetail(detail, SelectedStore?.Name);

    // ═══════════════════════════════════════════════════════════════
    // HELPERS
    // ═══════════════════════════════════════════════════════════════

    private void ResetEntryFields()
    {
        _currentProductId     = string.Empty;
        _currentBatchId       = null;
        _currentPurchaseRate  = 0;
        _currentWholesaleRate = 0;
        _currentProductName   = string.Empty;
        _currentProductUnit   = string.Empty;
        _currentAvailableQty  = 0;
        _currentMrp           = 0;
        SelectedProductDisplay = string.Empty;
        ProductSearch          = string.Empty;
        EntryQty               = 1;
        EntryFreeQty           = 0;
        EntryRateWithGst       = 0;
        EntryDiscountPercent   = 0;
        EntryDiscountAmount    = 0;
        EntryGstPercent        = 0;
    }

    private void SetStatus(string msg) => StatusMessage = msg;

    // ═══════════════════════════════════════════════════════════════
    // SALE RETURN
    // ═══════════════════════════════════════════════════════════════

    /// <summary>Raised when user clicks Sale Return — passes the selected sale's id.</summary>
    public event Action<string>? SaleReturnRequested;

    [RelayCommand]
    public void OpenSaleReturn()
    {
        if (SelectedTodaySale != null && !string.IsNullOrEmpty(SelectedTodaySale.Id))
        {
            SaleReturnRequested?.Invoke(SelectedTodaySale.Id);
        }
        else
        {
            SaleReturnRequested?.Invoke(string.Empty);
        }
    }
}
