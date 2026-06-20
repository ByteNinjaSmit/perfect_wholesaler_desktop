using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

/// <summary>
/// Franchise Sale Invoice — the central warehouse SELLS stock to a franchise/store
/// at the product's wholesale rate. Mirrors the Sale Invoice screen but the header
/// picks a buyer store (not a customer) and the source is always the warehouse.
///   Source : central warehouse (resolved once at init)
///   Buyer  : a franchise/store the user selects
///   Pricing: rate billed = wholesale rate → becomes the store's purchase cost
/// </summary>
public partial class FranchiseSalesViewModel : BaseViewModel
{
    private readonly IAuthService            _authService;
    private readonly IProductService         _productService;
    private readonly IInventoryService       _inventoryService;
    private readonly IFranchiseSalesService  _franchiseService;
    private readonly IStoreService           _storeService;

    // ── Source warehouse (seller) ─────────────────────────────────
    private string _warehouseId = string.Empty;
    [ObservableProperty] private string _warehouseName = "Warehouse (Central)";

    // ── Buyer franchise / store ───────────────────────────────────
    [ObservableProperty] private ObservableCollection<Store> _stores = new();
    [ObservableProperty] private Store?                      _selectedStore;
    [ObservableProperty] private bool                        _storeComboEnabled = true;

    // ── Bill header ───────────────────────────────────────────────
    [ObservableProperty] private DateTime  _billDate = DateTime.Now;
    [ObservableProperty] private string    _billType = "Cash";
    [ObservableProperty] private DateTime? _dueDate;
    [ObservableProperty] private bool      _isCredit;
    [ObservableProperty] private string    _billNo = string.Empty;

    // ── Reference / extras ────────────────────────────────────────
    [ObservableProperty] private string  _refBillPerson = string.Empty;
    [ObservableProperty] private string  _refBillNo     = string.Empty;
    [ObservableProperty] private string  _narration     = string.Empty;

    // ── Product entry row ─────────────────────────────────────────
    [ObservableProperty] private string  _productSearch         = string.Empty;
    [ObservableProperty] private bool    _isFullSearch;
    [ObservableProperty] private decimal _entryQty              = 1;
    [ObservableProperty] private decimal _entryMrp;
    [ObservableProperty] private decimal _entryRateWithGst;
    [ObservableProperty] private decimal _entryDiscountPercent;
    [ObservableProperty] private decimal _entryDiscountAmount;
    [ObservableProperty] private decimal _entryGstPercent;
    [ObservableProperty] private string  _selectedProductDisplay = string.Empty;
    [ObservableProperty] private bool    _isSearchDropdownOpen;

    // Currently loaded product (from warehouse inventory)
    private string  _currentProductId    = string.Empty;
    private string  _currentProductName  = string.Empty;
    private string  _currentProductUnit  = string.Empty;
    private decimal _currentAvailableQty = 0;
    private decimal _currentMrp          = 0;
    private decimal _currentRetailRate   = 0;   // product retail → becomes store's customer rate
    private decimal _currentWholesaleRate = 0;
    private bool    _isLiveSearching;

    // Currently selected warehouse batch (null = server FIFO)
    private string?  _currentBatchId      = null;
    private decimal  _currentPurchaseRate = 0;
    private bool    _syncingLineDiscount;
    private bool    _syncingReceived;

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

    [ObservableProperty] private SaleInvoiceItem? _selectedInvoiceItem;

    // ── UI state ──────────────────────────────────────────────────
    [ObservableProperty] private bool    _isPastBillsPanelVisible;
    [ObservableProperty] private string  _printerStatus     = "Connected";
    [ObservableProperty] private string  _internetStatus    = "Online";
    [ObservableProperty] private bool    _isTodaySalesLoading;
    [ObservableProperty] private int     _todayBillCount;
    [ObservableProperty] private decimal _todayGrandTotal;

    // ── Today's-Sales live filters ──
    [ObservableProperty] private string _filterBillNo = string.Empty;
    [ObservableProperty] private string _filterAmount = string.Empty;
    [ObservableProperty] private string _filterText   = string.Empty;
    [ObservableProperty] private string _filterAny    = string.Empty;
    [ObservableProperty] private bool   _showCreditOnly;

    private readonly List<FranchiseSaleListItem> _allTodaySales = new();

    public ObservableCollection<SaleInvoiceItem>        InvoiceItems         { get; } = new();
    public ObservableCollection<InventoryItem>          ProductSearchResults { get; } = new();
    public ObservableCollection<FranchiseSaleListItem>  TodaySales           { get; } = new();
    public List<string> BillTypes { get; } = new() { "Cash", "Credit", "UPI", "Estimate" };

    [ObservableProperty] private FranchiseSaleListItem? _selectedTodaySale;

    public FranchiseSalesViewModel(
        IAuthService            authService,
        IProductService         productService,
        IInventoryService       inventoryService,
        IFranchiseSalesService  franchiseService,
        IStoreService           storeService)
    {
        _authService      = authService;
        _productService   = productService;
        _inventoryService = inventoryService;
        _franchiseService = franchiseService;
        _storeService     = storeService;

        var clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        clockTimer.Tick += (_, _) => BillDate = DateTime.Now;
        clockTimer.Start();
    }

    // ═══════════════════════════════════════════════════════════════
    // INIT
    // ═══════════════════════════════════════════════════════════════

    [RelayCommand]
    public async Task InitAsync()
    {
        try
        {
            var warehouse = await _franchiseService.GetWarehouseAsync();
            if (warehouse != null && !string.IsNullOrWhiteSpace(warehouse.Id))
            {
                _warehouseId  = warehouse.Id;
                WarehouseName = string.IsNullOrWhiteSpace(warehouse.Name) ? "Warehouse (Central)" : warehouse.Name;
            }

            await LoadStoresAsync();
            BillNo = await _franchiseService.GetNextBillNoAsync();
            if (string.IsNullOrEmpty(BillNo))
                BillNo = $"FRS-{DateTime.Now:yyyyMMdd}-001";
            BillDate = DateTime.Now;
            ResetEntryFields();
        }
        catch
        {
            BillNo = $"FRS-{DateTime.Now:yyyyMMdd}-001";
        }
        _ = LoadTodaySalesAsync();
    }

    [RelayCommand]
    public async Task RefreshTodaySalesAsync() => await LoadTodaySalesAsync();

    private async Task LoadTodaySalesAsync()
    {
        IsTodaySalesLoading = true;
        try
        {
            var sales = await _franchiseService.GetTodayListAsync(SelectedStore?.Id);
            _allTodaySales.Clear();
            _allTodaySales.AddRange(sales.OrderByDescending(s => s.BillDate));
            TodayBillCount  = _allTodaySales.Count;
            TodayGrandTotal = _allTodaySales.Sum(s => s.GrandTotal);
            ApplyTodayFilter();
        }
        catch { /* silently ignore — panel shows empty state */ }
        finally { IsTodaySalesLoading = false; }
    }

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
        ApplyTodayFilter();
    }

    private void ApplyTodayFilter()
    {
        IEnumerable<FranchiseSaleListItem> q = _allTodaySales;
        const StringComparison ci = StringComparison.OrdinalIgnoreCase;

        if (ShowCreditOnly)
            q = q.Where(s => s.IsCredit || string.Equals(s.PaymentMethod, "credit", ci));
        if (!string.IsNullOrWhiteSpace(FilterBillNo))
            q = q.Where(s => (s.BillNo ?? string.Empty).Contains(FilterBillNo.Trim(), ci));
        if (!string.IsNullOrWhiteSpace(FilterAmount))
        {
            var amt = FilterAmount.Trim();
            q = q.Where(s => s.GrandTotal.ToString("0.##").Contains(amt) || s.GrandTotal.ToString("0").Contains(amt));
        }
        if (!string.IsNullOrWhiteSpace(FilterText))
        {
            var t = FilterText.Trim();
            q = q.Where(s => (s.FranchiseName ?? string.Empty).Contains(t, ci)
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
        if (value != null) _ = LoadTodaySalesAsync();
    }

    private async Task LoadStoresAsync()
    {
        // Franchise sale is a warehouse → store operation; the buyer is any active store.
        var allStores = await _storeService.GetAllAsync();
        Stores = new ObservableCollection<Store>(allStores);
        SelectedStore = Stores.FirstOrDefault();
        StoreComboEnabled = Stores.Count > 1;
    }

    // ═══════════════════════════════════════════════════════════════
    // PRODUCT SEARCH (warehouse stock)
    // ═══════════════════════════════════════════════════════════════

    [RelayCommand]
    public async Task SearchProductAsync()
    {
        var query = ProductSearch?.Trim();
        if (string.IsNullOrEmpty(query)) return;

        if (IsSearchDropdownOpen && ProductSearchResults.Count > 0)
        {
            SelectSearchResult(ProductSearchResults[0]);
            return;
        }

        SetBusy(true, "Searching…");
        try
        {
            var result = await _inventoryService.GetInventoryAsync(warehouse: true, search: query, page: 1, limit: 10);
            if (result.Items.Count > 1)
            {
                ProductSearchResults.Clear();
                foreach (var r in result.Items) ProductSearchResults.Add(r);
                IsSearchDropdownOpen = true;
                return;
            }

            var lookup = result.Items.FirstOrDefault();
            if (lookup?.Product == null)
            {
                SetStatus("Product not found in warehouse inventory.");
                return;
            }

            MapLookupToEntryRow(lookup);
            RequestBatchSelect();
        }
        catch (Exception ex)
        {
            SetStatus($"Search error: {ex.Message}");
        }
        finally { SetBusy(false, string.Empty); }
    }

    private void MapLookupToEntryRow(InventoryItem lookup)
    {
        var product = lookup.Product!;

        _currentProductId     = product.Id;
        _currentProductName   = product.Name;
        _currentProductUnit   = product.Unit;
        _currentAvailableQty  = lookup.AvailableQty;
        _currentMrp           = lookup.Mrp;
        _currentRetailRate    = lookup.RetailRate;
        _currentWholesaleRate = lookup.WholesaleRate;

        EntryGstPercent  = product.GstPercent;
        // Franchise sale is ALWAYS billed at the wholesale rate — strict, no retail fallback.
        // A 0 wholesale rate is mapped as-is; the user edits the entry rate manually.
        EntryRateWithGst = lookup.WholesaleRate;

        EntryDiscountPercent = 0;
        EntryDiscountAmount  = 0;
        EntryQty    = 1;
        EntryMrp = _currentMrp;

        SelectedProductDisplay = $"{product.Name}  [{product.Unit}]  Avail: {lookup.AvailableQty}";
        SetStatus(string.Empty);
    }

    partial void OnEntryDiscountPercentChanged(decimal value)
    {
        if (EntryRateWithGst > 0)
            EntryDiscountAmount = Math.Round(EntryRateWithGst * value / 100m, 2);
    }

    partial void OnEntryDiscountAmountChanged(decimal value)
    {
        if (EntryRateWithGst > 0)
            EntryDiscountPercent = Math.Round(value / EntryRateWithGst * 100m, 4);
    }

    partial void OnProductSearchChanged(string value)
    {
        if (value.Length < 2)
        {
            ProductSearchResults.Clear();
            IsSearchDropdownOpen = false;
            return;
        }
        _ = LiveSearchAsync(value);
    }

    partial void OnIsFullSearchChanged(bool value)
    {
        ProductSearchResults.Clear();
        IsSearchDropdownOpen = false;
    }

    private async Task LiveSearchAsync(string query)
    {
        if (_isLiveSearching) return;
        _isLiveSearching = true;
        try
        {
            var result = await _inventoryService.GetInventoryAsync(warehouse: true, search: query, page: 1, limit: 10);
            if (ProductSearch?.Trim() == query.Trim())
            {
                ProductSearchResults.Clear();
                foreach (var r in result.Items) ProductSearchResults.Add(r);
                IsSearchDropdownOpen = ProductSearchResults.Count > 0;
            }
        }
        catch { }
        finally { _isLiveSearching = false; }
    }

    [RelayCommand]
    public void SelectSearchResult(InventoryItem lookup)
    {
        MapLookupToEntryRow(lookup);
        ProductSearchResults.Clear();
        IsSearchDropdownOpen = false;
        RequestBatchSelect();
    }

    partial void OnReceivedAmountChanged(decimal value)
    {
        if (_syncingReceived) return;
        if (value > GrandTotal)
        {
            _syncingReceived = true;
            ReceivedAmount = GrandTotal;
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
        ReturnAmount = Math.Max(0, GrandTotal - value);
    }

    partial void OnLineDiscountPercentChanged(decimal value)
    {
        if (_syncingLineDiscount) return;
        _syncingLineDiscount = true;
        decimal subTotal = InvoiceItems.Sum(i => i.TotalAmount);
        LineDiscountAmount = subTotal > 0 ? Math.Round(subTotal * value / 100m, 2) : 0;
        _syncingLineDiscount = false;
        if (InvoiceItems.Count > 0) RecalculateTotals();
    }

    partial void OnLineDiscountAmountChanged(decimal value)
    {
        if (_syncingLineDiscount) return;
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
    // BATCH SELECTION (warehouse batches → storeId null)
    // ═══════════════════════════════════════════════════════════════

    private void RequestBatchSelect()
    {
        if (BatchSelectRequested == null)
        {
            AddProductFifo();
            return;
        }
        BatchSelectRequested.Invoke(_currentProductId, _currentProductName, null, true);
    }

    public void AddProductWithBatch(InventoryBatch batch)
    {
        _currentBatchId      = batch.Id;
        _currentPurchaseRate = batch.PurchaseRate;

        // Master (product-level) values resolved in MapLookupToEntryRow — used as the
        // fallback when a warehouse batch carries no price/MRP of its own.
        decimal masterWholesale = _currentWholesaleRate;
        decimal masterMrp       = _currentMrp;

        // Map the SELECTED batch — prefer its own values, fall back to the product master.
        // Rate: ALWAYS wholesale (batch → master), NEVER retail. If both are 0 the rate stays
        // 0 and the user edits the entry rate manually.
        _currentWholesaleRate = batch.WholesaleRate > 0 ? batch.WholesaleRate : masterWholesale;
        _currentRetailRate    = batch.RetailRate    > 0 ? batch.RetailRate    : _currentRetailRate;
        _currentMrp           = batch.Mrp           > 0 ? batch.Mrp           : masterMrp;

        EntryRateWithGst = _currentWholesaleRate;
        EntryMrp         = _currentMrp;

        _currentAvailableQty = batch.RemainingQty;
        SelectedProductDisplay = $"{_currentProductName}  [{_currentProductUnit}]  Batch: {batch.BatchDateDisplay}  Avail: {batch.RemainingQty}";
        AddProduct();
    }

    public void AddProductFifo()
    {
        _currentBatchId      = null;
        _currentPurchaseRate = 0;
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
        if (EntryQty > _currentAvailableQty)
        {
            SetStatus($"Insufficient warehouse stock. Available: {_currentAvailableQty}");
            return;
        }

        var existing = InvoiceItems.FirstOrDefault(i =>
            i.ProductId == _currentProductId && i.BatchId == _currentBatchId);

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
        decimal inclRate       = EntryRateWithGst;
        decimal taxableRate    = gstFactor > 0 ? Math.Round(inclRate / gstFactor, 4) : inclRate;
        decimal discAmtPerUnit = Math.Round(inclRate * EntryDiscountPercent / 100m, 4);
        decimal effRateWithGst = Math.Round(inclRate - discAmtPerUnit, 2);
        decimal effTaxable     = gstFactor > 0 ? (inclRate - discAmtPerUnit) / gstFactor : (inclRate - discAmtPerUnit);
        decimal totalTaxable   = Math.Round(effTaxable * EntryQty, 2);
        decimal gstAmount      = Math.Round(totalTaxable * EntryGstPercent / 100m, 2);
        decimal totalAmount    = Math.Round((inclRate - discAmtPerUnit) * EntryQty, 2);
        decimal discAmt        = Math.Round(discAmtPerUnit * EntryQty, 2);
        decimal mrpDiscPct = _currentMrp > 0 ? Math.Round((_currentMrp - effRateWithGst) / _currentMrp * 100m, 2) : 0;

        return new SaleInvoiceItem
        {
            No                 = InvoiceItems.Count + 1,
            ProductId          = _currentProductId,
            BatchId            = _currentBatchId,
            PurchaseRate       = _currentPurchaseRate,
            // In the franchise context, we now map WholesaleRate directly to the wholesale rate.
            WholesaleRate      = _currentWholesaleRate,
            ProductName        = _currentProductName,
            Unit               = _currentProductUnit,
            Qty                = EntryQty,
            FreeQty            = 0,
            AvailableQty       = _currentAvailableQty,
            Mrp                = EntryMrp,
            DiscountPercent    = EntryDiscountPercent,
            DiscountAmount     = discAmt,
            MrpDiscountPercent = EntryMrp > 0 ? Math.Round((EntryMrp - effRateWithGst) / EntryMrp * 100m, 2) : 0,
            MrpDiscountAmount  = Math.Round((EntryMrp - effRateWithGst) * EntryQty, 2),
            TaxableRate        = taxableRate,
            GstPercent         = EntryGstPercent,
            RateWithGst        = effRateWithGst,
            TotalTaxable       = totalTaxable,
            TotalMrp           = Math.Round(EntryMrp * EntryQty, 2),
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
        item.MrpDiscountPercent = item.Mrp > 0 ? Math.Round((item.Mrp - effRateWithGst) / item.Mrp * 100m, 2) : 0;
        item.MrpDiscountAmount  = Math.Round((item.Mrp - effRateWithGst) * newQty, 2);
    }

    // ═══════════════════════════════════════════════════════════════
    // REMOVE / EDIT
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

    public event Action? FocusBarcodeRequested;
    public event Action? FocusQtyRequested;
    public event Action? FocusRateRequested;
    /// <summary>Raised after a confirmed sale so the view can offer Sale (warehouse) + Purchase (store) prints.</summary>
    public event Action<SalesPrintData, PurchasePrintData>? PrintOptionsRequested;
    /// <summary>Raised when a confirmed/estimate bill must open read-only (draft bills load into the form instead).</summary>
    public event Action<SaleDetail, string, string>? ViewSaleRequested;
    public event Func<decimal, bool, PaymentSplitResult?>? ShowPaymentSplitDialog;

    /// <summary>Raised when a product is resolved and a batch must be chosen (warehouse batches).</summary>
    public event Action<string, string, string?, bool>? BatchSelectRequested;

    [RelayCommand]
    public void EditSelectedQty()
    {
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
        _currentRetailRate    = item.WholesaleRate;
        _currentWholesaleRate = item.WholesaleRate;
        _currentProductName   = item.ProductName;
        _currentProductUnit   = item.Unit;
        _currentAvailableQty  = item.AvailableQty + item.Qty;
        _currentMrp           = item.Mrp;
        EntryGstPercent       = item.GstPercent;
        decimal perUnitDisc   = item.Qty > 0 ? item.DiscountAmount / item.Qty : 0;
        EntryRateWithGst      = Math.Round(item.RateWithGst + perUnitDisc, 2);
        EntryDiscountPercent  = item.DiscountPercent;
        EntryDiscountAmount   = Math.Round(EntryRateWithGst * item.DiscountPercent / 100m, 2);
        EntryQty              = item.Qty;
        EntryMrp              = item.Mrp;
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

        decimal mrpDiscount   = mrpSum - subTotal;
        decimal afterLineDisc = subTotal - lineDiscAmt;
        decimal beforeRound   = afterLineDisc + FreightCharges;
        decimal rounded       = Math.Round(beforeRound);
        decimal roundOff      = Math.Round(rounded - beforeRound, 2);

        TotalQty      = qty;
        TotalMrp      = mrpSum;
        TaxableAmount = Math.Round(taxable, 2);
        Cgst          = Math.Round(gstSum / 2m, 2);
        Sgst          = Math.Round(gstSum / 2m, 2);
        TotalDiscount = Math.Round(mrpDiscount + lineDiscAmt, 2);
        RoundOff      = roundOff;
        GrandTotal    = rounded;

        _syncingReceived = true;
        ReceivedAmount   = rounded;
        _syncingReceived = false;
        ReturnAmount     = 0;
    }

    // ═══════════════════════════════════════════════════════════════
    // INLINE GRID EDIT — recompute a single row from the edited cell,
    // then roll the change up into the bill totals. The net GST-inclusive
    // wholesale rate (RateWithGst) is treated as the authoritative price.
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Re-derive one invoice row after a grid cell was edited. <paramref name="columnHeader"/>
    /// tells which field drove the change so dependent fields are back-solved correctly.
    /// </summary>
    public void RecalcEditedRow(SaleInvoiceItem item, string columnHeader)
    {
        if (item == null) return;

        if (item.Qty <= 0) item.Qty = 1;
        if (item.GstPercent < 0) item.GstPercent = 0;
        if (item.Mrp < 0) item.Mrp = 0;

        switch (columnHeader)
        {
            // Total Amount drives the per-unit net rate.
            case "Total Amount":
                if (item.TotalAmount < 0) item.TotalAmount = 0;
                item.RateWithGst = item.Qty > 0 ? Math.Round(item.TotalAmount / item.Qty, 2) : 0;
                break;

            // Discount (rupees vs MRP, whole line) drives the per-unit net rate.
            case "Discount":
                if (item.MrpDiscountAmount < 0) item.MrpDiscountAmount = 0;
                decimal discPerUnit = item.Qty > 0 ? item.MrpDiscountAmount / item.Qty : 0;
                item.RateWithGst = Math.Round(Math.Max(0, item.Mrp - discPerUnit), 2);
                break;

            // Qty / MRP / Rate / GST% — keep RateWithGst, recompute everything below.
            default:
                if (item.RateWithGst < 0) item.RateWithGst = 0;
                break;
        }

        NormalizeRow(item);
        RecalculateTotals();
    }

    /// <summary>Recompute every derived field of a row from (Qty, Mrp, RateWithGst, GstPercent).</summary>
    private static void NormalizeRow(SaleInvoiceItem item)
    {
        decimal qty       = item.Qty;
        decimal net       = item.RateWithGst;                 // per-unit, GST-inclusive, after discount
        decimal gstFactor = 1m + item.GstPercent / 100m;

        decimal taxableRate  = gstFactor > 0 ? Math.Round(net / gstFactor, 4) : net;
        decimal totalTaxable = Math.Round(taxableRate * qty, 2);
        decimal gstAmount    = Math.Round(totalTaxable * item.GstPercent / 100m, 2);
        decimal totalAmount  = Math.Round(net * qty, 2);
        decimal mrpDiscAmt   = Math.Round(Math.Max(0, item.Mrp - net) * qty, 2);

        item.TaxableRate        = taxableRate;
        item.TotalTaxable       = totalTaxable;
        item.GstAmount          = gstAmount;
        item.CgstAmount         = Math.Round(gstAmount / 2m, 2);
        item.SgstAmount         = Math.Round(gstAmount / 2m, 2);
        item.TotalAmount        = totalAmount;
        item.TotalMrp           = Math.Round(item.Mrp * qty, 2);
        item.MrpDiscountAmount  = mrpDiscAmt;
        item.MrpDiscountPercent = item.Mrp > 0 ? Math.Round((item.Mrp - net) / item.Mrp * 100m, 2) : 0;
        // Payload discount mirrors the MRP saving so the store's purchase doc stays consistent.
        // Clamp ≥0 — server rejects negative discount % (when the rate is edited above MRP).
        item.DiscountAmount     = mrpDiscAmt;
        item.DiscountPercent    = Math.Max(0, item.MrpDiscountPercent);
    }

    // ═══════════════════════════════════════════════════════════════
    // SAVE
    // ═══════════════════════════════════════════════════════════════

    [RelayCommand]
    public async Task SaveAndPrintAsync()
    {
        if (InvoiceItems.Count == 0) { MessageBox.Show("Add at least one product before saving.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
        var result = ShowPaymentSplitDialog?.Invoke(GrandTotal, true);
        if (result == null) return;
        await SaveCoreAsync(triggerPrint: true, paymentResult: result);
    }

    [RelayCommand]
    public async Task SaveAsync()
    {
        if (InvoiceItems.Count == 0) { MessageBox.Show("Add at least one product before saving.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
        var result = ShowPaymentSplitDialog?.Invoke(GrandTotal, false);
        if (result == null) return;
        await SaveCoreAsync(triggerPrint: false, paymentResult: result);
    }

    [RelayCommand]
    public async Task HoldBillAsync() => await SaveCoreAsync(asDraft: true);

    private async Task SaveCoreAsync(bool triggerPrint = false, bool asDraft = false, PaymentSplitResult? paymentResult = null)
    {
        if (InvoiceItems.Count == 0)
        {
            MessageBox.Show("Add at least one product before saving.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (string.IsNullOrEmpty(_warehouseId))
        {
            MessageBox.Show("No source warehouse configured.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (string.IsNullOrEmpty(SelectedStore?.Id))
        {
            MessageBox.Show("Select a buyer franchise/store first.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        SetBusy(true, asDraft ? "Holding bill…" : "Saving franchise sale…");
        try
        {
            var request = BuildCreateRequest(paymentResult);
            request.Status = asDraft ? "draft" : "confirmed";

            var result = await _franchiseService.CreateWithPayloadAsync(request);

            if (result.Success)
            {
                var savedBillNo = result.Data?.BillNo ?? BillNo;
                LastBillAmount  = GrandTotal;

                // Build both prints BEFORE the bill is reset (they snapshot the live grid).
                SalesPrintData?    salePrint     = (triggerPrint && !asDraft) ? BuildPrintData(savedBillNo, paymentResult) : null;
                PurchasePrintData? purchasePrint = (triggerPrint && !asDraft) ? BuildPurchasePrintData(savedBillNo) : null;

                SetStatus(asDraft
                    ? $"Bill {savedBillNo} held (draft — no stock/payment posted)."
                    : $"Franchise sale saved. Bill No: {savedBillNo}");

                await ResetBillAsync();
                _ = LoadTodaySalesAsync();

                if (salePrint != null && purchasePrint != null)
                    PrintOptionsRequested?.Invoke(salePrint, purchasePrint);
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
        return new SalesPrintData
        {
            FirmName        = WarehouseName,
            BillNo          = billNo,
            BillDate        = BillDate,
            BillType        = BillType,
            CustomerName    = SelectedStore?.Name ?? string.Empty,
            CustomerAddress = string.Empty,
            CustomerMobile  = string.Empty,
            CustomerGstin   = string.Empty,
            Items           = InvoiceItems.ToList(),
            TaxableAmount   = TaxableAmount,
            Cgst            = Cgst,
            Sgst            = Sgst,
            TotalDiscount   = TotalDiscount,
            FreightCharges  = FreightCharges,
            RoundOff        = RoundOff,
            GrandTotal      = GrandTotal,
            ReceivedAmount  = paidTotal,
            ReturnAmount    = returnAmt,
            CashAmount      = paymentResult?.CashAmount ?? ReceivedAmount,
            BankAmount      = paymentResult?.BankAmount ?? 0m,
            Narration       = Narration,
            PrintCount      = paymentResult?.PrintCount ?? 1,
        };
    }

    // The store's PURCHASE document: warehouse = supplier, store = buyer firm. Built from the
    // live grid. Rate billed (RateWithGst) becomes the store's purchase cost per unit.
    private PurchasePrintData BuildPurchasePrintData(string billNo)
    {
        return new PurchasePrintData
        {
            FirmName      = SelectedStore?.Name ?? "Store",
            BillNo        = billNo,
            BillDate      = BillDate,
            BillType      = "Purchase (Franchise)",
            SupplierName  = WarehouseName,
            RefBillPerson = RefBillPerson,
            RefBillNo     = RefBillNo,
            Items = InvoiceItems.Select(i => new PurchaseInvoiceItem
            {
                No              = i.No,
                ProductId       = i.ProductId,
                ProductName     = i.ProductName,
                Unit            = i.Unit,
                Qty             = i.Qty,
                FreeQty         = i.FreeQty,
                Mrp             = i.Mrp,
                GstPercent      = i.GstPercent,
                DiscountPercent = i.DiscountPercent,
                DiscountAmount  = i.DiscountAmount,
                TaxableRate     = i.TaxableRate,
                RateWithGst     = i.RateWithGst,   // store's per-unit purchase cost (GST incl)
                WholesaleRate   = i.WholesaleRate,
                TotalTaxable    = i.TotalTaxable,
                TotalAmount     = i.TotalAmount,
            }).ToList(),
            TaxableAmount  = TaxableAmount,
            Sgst           = Cgst + Sgst,
            TotalDiscount  = TotalDiscount,
            FreightCharges = FreightCharges,
            RoundOff       = RoundOff,
            GrandTotal     = GrandTotal,
            TotalQty       = TotalQty,
        };
    }

    // Store PURCHASE document rebuilt from a saved bill (for reprint).
    private PurchasePrintData BuildPurchasePrintDataFromDetail(SaleDetail detail)
    {
        var s     = detail.Summary;
        var store = Stores.FirstOrDefault(x => x.Id == detail.StoreId);
        var items = BuildItemsFromDetail(detail);
        return new PurchasePrintData
        {
            FirmName      = store?.Name ?? "Store",
            BillNo        = detail.BillNo,
            BillDate      = detail.BillDate,
            BillType      = "Purchase (Franchise)",
            SupplierName  = WarehouseName,
            RefBillPerson = detail.RefBillPerson,
            RefBillNo     = detail.RefBillNo,
            Items = items.Select(i => new PurchaseInvoiceItem
            {
                No              = i.No,
                ProductId       = i.ProductId,
                ProductName     = i.ProductName,
                Unit            = i.Unit,
                Qty             = i.Qty,
                FreeQty         = i.FreeQty,
                Mrp             = i.Mrp,
                GstPercent      = i.GstPercent,
                DiscountPercent = i.DiscountPercent,
                DiscountAmount  = i.DiscountAmount,
                TaxableRate     = i.TaxableRate,
                RateWithGst     = i.RateWithGst,
                WholesaleRate   = i.WholesaleRate,
                TotalTaxable    = i.TotalTaxable,
                TotalAmount     = i.TotalAmount,
            }).ToList(),
            TaxableAmount  = s?.TaxableAmount ?? 0,
            Sgst           = (s?.CgstAmount ?? 0) + (s?.SgstAmount ?? 0),
            TotalDiscount  = s?.TotalDiscountAmount ?? 0,
            FreightCharges = detail.FreightCharges,
            RoundOff       = s?.RoundOff ?? 0,
            GrandTotal     = s == null ? 0 : (s.GrandTotal > 0 ? s.GrandTotal : s.FinalAmount),
            TotalQty       = items.Sum(i => i.Qty),
        };
    }

    private CreateFranchiseSaleRequest BuildCreateRequest(PaymentSplitResult? paymentResult = null)
    {
        decimal paidAmount;
        string  paymentMethod;
        var     paymentSplits = new List<SalePaymentSplit>();

        if (paymentResult != null)
        {
            paidAmount = paymentResult.CashAmount + paymentResult.BankAmount;
            if (paymentResult.CashAmount > 0)
                paymentSplits.Add(new SalePaymentSplit { Method = "cash", Amount = paymentResult.CashAmount, AccountId = paymentResult.CashAccountId });
            if (paymentResult.BankAmount > 0)
                paymentSplits.Add(new SalePaymentSplit { Method = "upi", Amount = paymentResult.BankAmount, AccountId = paymentResult.BankAccountId });
            // Unpaid balance carried on the store's account (no Cash & Bank leg).
            if (paymentResult.CreditAmount > 0)
                paymentSplits.Add(new SalePaymentSplit { Method = "credit", Amount = paymentResult.CreditAmount });
            paymentMethod = paymentSplits.FirstOrDefault()?.Method ?? "cash";
        }
        else
        {
            paidAmount    = ReceivedAmount;
            paymentMethod = BillType.ToLower() switch { "credit" => "credit", "upi" => "upi", _ => "cash" };
        }

        decimal returnAmount = Math.Max(0, GrandTotal - paidAmount);
        decimal subTotal     = InvoiceItems.Sum(i => i.TotalAmount);
        decimal lineDiscAmt  = LineDiscountAmount;

        return new CreateFranchiseSaleRequest
        {
            WarehouseId    = _warehouseId,
            StoreId        = SelectedStore?.Id ?? string.Empty,
            DueDate        = DueDate?.ToString("yyyy-MM-dd"),
            IsCredit       = IsCredit || BillType == "Credit" || (paymentResult?.CreditAmount ?? 0m) > 0,
            Narration      = Narration,
            FreightCharges = FreightCharges,
            BillDate       = BillDate.ToString("yyyy-MM-ddTHH:mm:ss"),
            BillType       = BillType == "Estimate" ? "estimate" : "invoice",
            PaymentMethod  = paymentMethod,
            PaidAmount     = paidAmount,
            PaymentSplits  = paymentSplits,
            ReturnAmount   = returnAmount,
            TotalMrp       = TotalMrp,
            Items = InvoiceItems.Select(item => new SaleItemPayload
            {
                ProductId       = item.ProductId,
                BatchId         = item.BatchId,
                Qty             = item.Qty,
                FreeQty         = item.FreeQty,
                Rate            = item.TaxableRate,
                // Store purchase cost = the wholesale rate billed (GST-inclusive sell rate).
                WholesaleRate   = item.RateWithGst,
                // Store's customer-facing rate = product retail (carried in WholesaleRate field).
                RetailRate      = item.WholesaleRate,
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

    [RelayCommand]
    public async Task ResetBillAsync()
    {
        InvoiceItems.Clear();
        RefBillPerson       = string.Empty;
        RefBillNo           = string.Empty;
        Narration           = string.Empty;
        ReceivedAmount      = 0;
        ReturnAmount        = 0;
        LineDiscountPercent = 0;
        LineDiscountAmount  = 0;
        FreightCharges      = 0;
        IsCredit            = false;
        BillType            = "Cash";
        DueDate             = null;
        BillDate            = DateTime.Now;
        ResetEntryFields();
        RecalculateTotals();
        try
        {
            BillNo = await _franchiseService.GetNextBillNoAsync();
            if (string.IsNullOrEmpty(BillNo))
                BillNo = $"FRS-{DateTime.Now:yyyyMMdd}-001";
        }
        catch { BillNo = $"FRS-{DateTime.Now:yyyyMMdd}-001"; }
    }

    // ═══════════════════════════════════════════════════════════════
    // BILL TYPE / PANEL TOGGLE
    // ═══════════════════════════════════════════════════════════════

    [RelayCommand]
    public void ToggleBillType()
    {
        var idx = BillTypes.IndexOf(BillType);
        BillType = BillTypes[(idx + 1) % BillTypes.Count];
        IsCredit = BillType == "Credit";
    }

    [RelayCommand]
    public void TogglePastBillsPanel() => IsPastBillsPanelVisible = !IsPastBillsPanelVisible;

    // ═══════════════════════════════════════════════════════════════
    // LOAD / REPRINT / CANCEL SAVED BILL
    // ═══════════════════════════════════════════════════════════════

    [RelayCommand]
    public async Task LoadSaleAsync(FranchiseSaleListItem? sale)
    {
        if (sale == null || string.IsNullOrEmpty(sale.Id)) return;

        SetBusy(true, "Loading bill…");
        try
        {
            var detail = await _franchiseService.GetDetailAsync(sale.Id);
            if (detail == null) { SetError("Bill not found."); return; }

            // Only HELD (draft) bills load back into the editable invoice. A confirmed/
            // estimate bill is already posted — it opens in a read-only viewer instead.
            bool isDraft = string.Equals(detail.Status, "draft", StringComparison.OrdinalIgnoreCase);
            if (!isDraft)
            {
                var storeName = Stores.FirstOrDefault(s => s.Id == detail.StoreId)?.Name
                                ?? sale.FranchiseName ?? string.Empty;
                ViewSaleRequested?.Invoke(detail, WarehouseName, storeName);
                SetStatus($"Viewing saved bill {detail.BillNo} (read only).");
                return;
            }

            await ResetBillAsync();

            RefBillPerson = detail.RefBillPerson;
            RefBillNo     = detail.RefBillNo;
            Narration     = detail.Narration;
            IsCredit      = detail.IsCredit;
            BillDate      = detail.BillDate;
            FreightCharges = detail.FreightCharges;
            BillType      = string.Equals(detail.BillType, "estimate", StringComparison.OrdinalIgnoreCase)
                ? "Estimate"
                : detail.PaymentMethod?.ToLowerInvariant() switch
                {
                    "credit" => "Credit",
                    "upi"    => "UPI",
                    _        => "Cash",
                };

            // Point the buyer combo at this bill's store.
            var store = Stores.FirstOrDefault(s => s.Id == detail.StoreId);
            if (store != null) SelectedStore = store;

            InvoiceItems.Clear();
            foreach (var item in BuildItemsFromDetail(detail))
                InvoiceItems.Add(item);

            RecalculateTotals();

            BillNo = detail.BillNo;
            _syncingReceived = true;
            ReceivedAmount = detail.PaidAmount;
            _syncingReceived = false;
            ReturnAmount = detail.ReturnAmount;

            SetStatus($"Viewing saved bill {detail.BillNo}");
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    [RelayCommand]
    public async Task ReprintSaleAsync(FranchiseSaleListItem? sale)
    {
        if (sale == null || string.IsNullOrEmpty(sale.Id)) return;

        SetBusy(true, "Preparing print…");
        try
        {
            var detail = await _franchiseService.GetDetailAsync(sale.Id);
            if (detail == null) { SetError("Bill not found."); return; }
            PrintOptionsRequested?.Invoke(BuildPrintDataFromDetail(detail), BuildPurchasePrintDataFromDetail(detail));
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    [RelayCommand]
    public async Task DeleteSaleAsync(FranchiseSaleListItem? sale)
    {
        if (sale == null || string.IsNullOrEmpty(sale.Id)) return;

        var confirm = MessageBox.Show(
            $"Cancel franchise sale {sale.BillNo}? Stock returns to the warehouse and is removed from the store. This cannot be undone.",
            "Cancel Franchise Sale", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes) return;

        SetBusy(true, "Cancelling bill…");
        try
        {
            var result = await _franchiseService.CancelAsync(sale.Id);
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

    private List<SaleInvoiceItem> BuildItemsFromDetail(SaleDetail detail)
    {
        var list = new List<SaleInvoiceItem>();
        int no = 1;
        foreach (var it in detail.Items)
        {
            decimal gstAmt = it.GstAmount;
            list.Add(new SaleInvoiceItem
            {
                No                 = no++,
                ProductId          = it.ProductId,
                ProductName        = it.ProductName,
                Unit               = it.Unit,
                Qty                = it.Qty,
                FreeQty            = it.FreeQty,
                AvailableQty       = it.Qty,
                Mrp                = it.Mrp,
                DiscountPercent    = it.DiscountPercent,
                DiscountAmount     = it.DiscountAmount,
                TaxableRate        = it.Rate,
                GstPercent         = it.GstPercent,
                RateWithGst        = it.WholesaleRate > 0 ? it.WholesaleRate : it.RetailRate,
                TotalTaxable       = it.TaxableAmount,
                TotalMrp           = Math.Round(it.Mrp * it.Qty, 2),
                TotalAmount        = it.TotalAmount,
                GstAmount          = gstAmt,
                CgstAmount         = Math.Round(gstAmt / 2m, 2),
                SgstAmount         = Math.Round(gstAmt / 2m, 2),
                MrpDiscountPercent = it.Mrp > 0 ? Math.Round((it.Mrp - (it.WholesaleRate > 0 ? it.WholesaleRate : it.RetailRate)) / it.Mrp * 100m, 2) : 0,
                MrpDiscountAmount  = Math.Round((it.Mrp - (it.WholesaleRate > 0 ? it.WholesaleRate : it.RetailRate)) * it.Qty, 2),
            });
        }
        return list;
    }

    private SalesPrintData BuildPrintDataFromDetail(SaleDetail detail)
    {
        var s = detail.Summary;
        var store = Stores.FirstOrDefault(x => x.Id == detail.StoreId);
        return new SalesPrintData
        {
            FirmName        = WarehouseName,
            BillNo          = detail.BillNo,
            BillDate        = detail.BillDate,
            BillType        = detail.BillType,
            CustomerName    = store?.Name ?? string.Empty,
            CustomerAddress = string.Empty,
            CustomerMobile  = string.Empty,
            CustomerGstin   = string.Empty,
            Items           = BuildItemsFromDetail(detail),
            TaxableAmount   = s?.TaxableAmount ?? 0,
            Cgst            = s?.CgstAmount ?? 0,
            Sgst            = s?.SgstAmount ?? 0,
            TotalDiscount   = s?.TotalDiscountAmount ?? 0,
            FreightCharges  = detail.FreightCharges,
            RoundOff        = s?.RoundOff ?? 0,
            GrandTotal      = s == null ? 0 : (s.GrandTotal > 0 ? s.GrandTotal : s.FinalAmount),
            ReceivedAmount  = detail.PaidAmount,
            ReturnAmount    = detail.ReturnAmount,
            Narration       = detail.Narration,
        };
    }

    // ═══════════════════════════════════════════════════════════════
    // HELPERS
    // ═══════════════════════════════════════════════════════════════

    private void ResetEntryFields()
    {
        _currentProductId     = string.Empty;
        _currentBatchId       = null;
        _currentPurchaseRate  = 0;
        _currentWholesaleRate = 0;
        _currentRetailRate    = 0;
        _currentProductName   = string.Empty;
        _currentProductUnit   = string.Empty;
        _currentAvailableQty  = 0;
        _currentMrp           = 0;
        SelectedProductDisplay = string.Empty;
        ProductSearch          = string.Empty;
        EntryQty               = 1;
        EntryMrp               = 0;
        EntryRateWithGst       = 0;
        EntryDiscountPercent   = 0;
        EntryDiscountAmount    = 0;
        EntryGstPercent        = 0;
    }

    private void SetStatus(string msg) => StatusMessage = msg;
}
