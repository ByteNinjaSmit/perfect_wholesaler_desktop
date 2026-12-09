using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Models.BillDetail;
using POS.Client.Helpers;
using POS.Client.Helpers.BillDetail;
using POS.Client.Services;
using POS.Client.Services.Import;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

public partial class PurchaseViewModel : BaseViewModel
{
    private readonly IProductService  _productService;
    private readonly IPurchaseService _purchaseService;
    private readonly IAuthService     _authService;
    private readonly IStoreService    _storeService;
    private readonly INavigationService _navigationService;
    private readonly IPermissionService _permissions;
    private readonly IPurchaseExcelImportService _importService;

    // ── Purchase routing (replaces Within/Outside State dropdown) ─
    // GST split: "Within State"→SGST, "Outside State"→IGST
    private string _gstStateType            = "Within State";
    private string _selectedSupplierStateType = "Within State";

    public bool IsSuperAdmin    { get; private set; }
    public bool IsNotSuperAdmin => !IsSuperAdmin;

    [ObservableProperty] private string _purchaseSource      = "External Supplier";
    [ObservableProperty] private string _purchaseDestination = string.Empty;

    public ObservableCollection<string> SourceOptions      { get; } = new();
    public ObservableCollection<string> DestinationOptions { get; } = new();

    // ── Supplier / Party ──────────────────────────────────────────
    [ObservableProperty] private string _supplierEnglishName = string.Empty;
    [ObservableProperty] private string _supplierMarathiName = string.Empty;
    [ObservableProperty] private string _supplierAddress     = string.Empty;
    [ObservableProperty] private string _supplierMobile      = string.Empty;
    [ObservableProperty] private string _supplierGstin       = string.Empty;

    // ── Bill header ───────────────────────────────────────────────
    [ObservableProperty] private DateTime _billDate = POS.Client.Helpers.IstDateTime.Instant;
    [ObservableProperty] private string   _billNo   = string.Empty;
    [ObservableProperty] private string   _billType = "Credit";
    public List<string> BillTypes { get; } = new() { "Credit", "Cash", "UPI" };

    // ── Reference ────────────────────────────────────────────────
    [ObservableProperty] private string _refBillPerson = string.Empty;
    [ObservableProperty] private string _refBillNo     = string.Empty;

    // ── Product entry row ─────────────────────────────────────────
    [ObservableProperty] private string  _productSearch         = string.Empty;
    [ObservableProperty] private bool    _isFullSearch;
    [ObservableProperty] private decimal _entryQty              = 1;
    [ObservableProperty] private decimal _entryFreeQty;
    [ObservableProperty] private decimal _entryRate;            // taxable (pre-GST) purchase rate
    [ObservableProperty] private decimal _entryRateWithGst;     // auto-computed = entryRate * (1 + gst%)
    [ObservableProperty] private decimal _entryGstPercent;
    [ObservableProperty] private decimal _entryDiscountPercent;
    [ObservableProperty] private decimal _entryDiscountAmount;
    [ObservableProperty] private decimal _entryMarginPercent;
    [ObservableProperty] private decimal _entryMrp;
    [ObservableProperty] private decimal _entryRetailRate;
    [ObservableProperty] private decimal _entryWholesaleRate;
    [ObservableProperty] private decimal _entryCreditRate;
    [ObservableProperty] private bool    _showDetails;
    [ObservableProperty] private string  _selectedProductDisplay = string.Empty;
    [ObservableProperty] private bool    _isSearchDropdownOpen;
    [ObservableProperty] private bool    _isSupplierDropdownOpen;

    // ── Footer ────────────────────────────────────────────────────
    [ObservableProperty] private decimal _lineDiscountPercent;
    [ObservableProperty] private decimal _lineDiscountAmount;
    [ObservableProperty] private decimal _freightCharges;

    // ── Totals ────────────────────────────────────────────────────
    [ObservableProperty] private decimal _totalQty;
    [ObservableProperty] private decimal _withtaxAmount;
    [ObservableProperty] private decimal _taxableAmount;
    [ObservableProperty] private decimal _cgst;
    [ObservableProperty] private decimal _sgst;
    [ObservableProperty] private decimal _igst;
    [ObservableProperty] private decimal _totalDiscount;
    [ObservableProperty] private decimal _roundOff;
    [ObservableProperty] private decimal _grandTotal;

    // ── Selected grid row ─────────────────────────────────────────
    [ObservableProperty] private PurchaseInvoiceItem? _selectedInvoiceItem;

    // ── UI state ──────────────────────────────────────────────────
    [ObservableProperty] private string _printerStatus  = Helpers.PrintOutput.StatusText();
    [ObservableProperty] private string _pendingPayment = "0.00";

    // ── Loaded-for-view state ─────────────────────────────────────
    // Set when an existing bill is opened via "👁 View / Load this bill".
    // Items are immutable server-side once saved (cancel + recreate is the
    // only way to change them), so Save is blocked while this is true.
    [ObservableProperty] private bool    _isViewMode;
    private string? _loadedPurchaseId;

    // ── Right panel / Today's Purchases ───────────────────────────
    [ObservableProperty] private bool    _isPastBillsPanelVisible;
    [ObservableProperty] private bool    _isTodayPurchasesLoading;
    [ObservableProperty] private int     _todayBillCount;
    [ObservableProperty] private decimal _todayGrandTotal;

    [ObservableProperty] private string _filterBillNo   = string.Empty;
    [ObservableProperty] private string _filterAmount   = string.Empty;
    [ObservableProperty] private string _filterText     = string.Empty;
    [ObservableProperty] private string _filterAny      = string.Empty;
    [ObservableProperty] private bool   _showCreditOnly;

    private readonly List<PurchaseInvoice> _allTodayPurchases = new();
    public ObservableCollection<PurchaseInvoice> TodayPurchases { get; } = new();

    // ── Private state ─────────────────────────────────────────────
    private string  _currentProductId   = string.Empty;
    private string  _currentProductName = string.Empty;
    private string  _currentProductUnit = string.Empty;
    private CancellationTokenSource? _searchDebounce;
    private bool        _isSupplierSearching;
    private bool        _suppressSupplierSearch;
    private bool        _syncingLineDiscount;
    private bool        _syncingEntryRate;
    private bool        _mappingProduct;   // loading stored product prices: skip the MRP/margin recalculation
    private string?     _selectedSupplierId;
    private string?     _selectedStoreId;
    private List<Store> _storeList = new();

    public ObservableCollection<PurchaseInvoiceItem> InvoiceItems        { get; } = new();
    public ObservableCollection<Product>             ProductSearchResults { get; } = new();
    public ObservableCollection<Supplier>            SupplierSuggestions  { get; } = new();

    // ── Events for code-behind keyboard focus ─────────────────────
    public event Action? FocusBarcodeRequested;
    public event Action<string>? ProductNotFound;
    public event Action? FocusQtyRequested;
    public event Action? FocusRateRequested;
    public event Action<PurchasePrintData, bool>? PrintRequested;

    /// <summary>
    /// Asks the view to show the Payment &amp; Save dialog (args: grand total, print section).
    /// Returns the Cash / UPI / Credit split, or null when the user cancelled.
    /// </summary>
    public event Func<decimal, bool, PaymentSplitResult?>? ShowPaymentSplitDialog;

    /// <summary>
    /// Store whose Cash &amp; Bank accounts the supplier is paid from (null = warehouse / company level).
    /// Exposed for the view that wires the payment dialog.
    /// </summary>
    public string? PaymentScopeStoreId => _selectedStoreId;

    public PurchaseViewModel(IProductService productService, IPurchaseService purchaseService,
                             IAuthService authService, IStoreService storeService,
                             INavigationService navigationService,
                             IPermissionService permissions,
                             IPurchaseExcelImportService importService)
    {
        _permissions     = permissions;
        _importService   = importService;
        _productService  = productService;
        _purchaseService = purchaseService;
        _authService     = authService;
        _storeService    = storeService;
        _navigationService = navigationService;

        var user = authService.CurrentUser;
        IsSuperAdmin        = string.Equals(user?.Role, "super_admin", StringComparison.OrdinalIgnoreCase);
        PurchaseDestination = user?.StoreName ?? (IsSuperAdmin ? string.Empty : "Store");

        var clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        clockTimer.Tick += (_, _) => BillDate = POS.Client.Helpers.IstDateTime.Instant;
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
            BillNo = await _purchaseService.GetNextBillNoAsync();
            if (string.IsNullOrEmpty(BillNo))
                BillNo = $"PUR-{POS.Client.Helpers.IstDateTime.Instant:yyyyMMdd}-001";
        }
        catch { BillNo = $"PUR-{POS.Client.Helpers.IstDateTime.Instant:yyyyMMdd}-001"; }
        BillDate = POS.Client.Helpers.IstDateTime.Instant;
        ResetEntryFields();
        await LoadPurchaseRoutingOptionsAsync();

        // Show today's purchases in the right panel from the start
        // (setter triggers LoadTodayPurchasesAsync via OnIsPastBillsPanelVisibleChanged).
        IsPastBillsPanelVisible = true;
    }

    private async Task LoadPurchaseRoutingOptionsAsync()
    {
        try
        {
            _storeList = await _storeService.GetAllAsync();

            if (IsSuperAdmin)
            {
                DestinationOptions.Clear();
                DestinationOptions.Add("Warehouse");
                foreach (var s in _storeList) DestinationOptions.Add(s.Name);
                if (!DestinationOptions.Contains(PurchaseDestination))
                    PurchaseDestination = "Warehouse";
            }
            else
            {
                // Regular user: resolve their store ID from the store list
                _selectedStoreId = _storeList.FirstOrDefault(s =>
                    string.Equals(s.Name, PurchaseDestination, StringComparison.OrdinalIgnoreCase))?.Id;
            }

            RefreshSourceOptions();
        }
        catch { /* non-critical */ }
    }

    partial void OnPurchaseDestinationChanged(string value)
    {
        if (string.IsNullOrEmpty(value) || string.Equals(value, "Warehouse", StringComparison.OrdinalIgnoreCase))
            _selectedStoreId = null;
        else
            _selectedStoreId = _storeList.FirstOrDefault(s =>
                string.Equals(s.Name, value, StringComparison.OrdinalIgnoreCase))?.Id;

        RefreshSourceOptions();
    }

    private void RefreshSourceOptions()
    {
        SourceOptions.Clear();
        SourceOptions.Add("External Supplier");
        // Warehouse-as-source only makes sense when destination is a store
        if (_selectedStoreId != null)
            SourceOptions.Add("Warehouse");
        if (!SourceOptions.Contains(PurchaseSource))
            PurchaseSource = "External Supplier";
    }

    // ═══════════════════════════════════════════════════════════════
    // PRODUCT SEARCH (business-level, not store-scoped)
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
            Product? product;
            if (IsFullSearch)
            {
                var results = await _productService.SearchAsync(query);
                if (results.Count > 1)
                {
                    ProductSearchResults.Clear();
                    foreach (var r in results) ProductSearchResults.Add(r);
                    IsSearchDropdownOpen = true;
                    return;
                }
                product = results.FirstOrDefault();
            }
            else
            {
                product = await _productService.GetByBarcodeAsync(query);
            }

            if (product == null)
            {
                SetStatus("Product not found.");
                ProductNotFound?.Invoke("Product not found");
                return;
            }

            MapProductToEntryRow(product);
        }
        catch (Exception ex) { SetStatus($"Search error: {ex.Message}"); }
        finally { SetBusy(false, string.Empty); }
    }

    partial void OnProductSearchChanged(string value)
    {
        _searchDebounce?.Cancel();
        if (value.Length < 2)
        {
            ProductSearchResults.Clear();
            IsSearchDropdownOpen = false;
            return;
        }
        _searchDebounce = new CancellationTokenSource();
        _ = LiveSearchAsync(value, _searchDebounce.Token);
    }

    private async Task LiveSearchAsync(string query, CancellationToken ct)
    {
        try
        {
            await Task.Delay(180, ct);
            var results = await _productService.SearchAsync(query);
            if (ct.IsCancellationRequested) return;
            ProductSearchResults.Clear();
            foreach (var r in results) ProductSearchResults.Add(r);
            IsSearchDropdownOpen = ProductSearchResults.Count > 0;
        }
        catch (OperationCanceledException) { }
        catch { }
    }

    // ── Supplier live search ──────────────────────────────────────────
    partial void OnSupplierEnglishNameChanged(string value)
    {
        if (_suppressSupplierSearch) return;
        // Manual edit invalidates any previously picked supplier — force a fresh selection.
        _selectedSupplierId = null;
        if (value.Length < 2)
        {
            SupplierSuggestions.Clear();
            IsSupplierDropdownOpen = false;
            return;
        }
        _ = LiveSupplierSearchAsync(value);
    }

    private async Task LiveSupplierSearchAsync(string query)
    {
        if (_isSupplierSearching) return;
        _isSupplierSearching = true;
        try
        {
            var results = await _purchaseService.SearchSuppliersAsync(query);
            if (SupplierEnglishName?.Trim() == query.Trim())
            {
                SupplierSuggestions.Clear();
                foreach (var s in results) SupplierSuggestions.Add(s);
                IsSupplierDropdownOpen = SupplierSuggestions.Count > 0;
            }
        }
        catch { }
        finally { _isSupplierSearching = false; }
    }

    public void SelectFirstSupplierSuggestion()
    {
        if (SupplierSuggestions.Count > 0)
            SelectSupplierCommand.Execute(SupplierSuggestions[0]);
    }

    [RelayCommand]
    public void SelectSearchResult(Product product)
    {
        MapProductToEntryRow(product);
        ProductSearchResults.Clear();
        IsSearchDropdownOpen = false;
        ProductSearch = string.Empty;
        FocusQtyRequested?.Invoke();
    }

    private void MapProductToEntryRow(Product product)
    {
        _currentProductId   = product.Id.ToString();
        _currentProductName = product.Name;
        _currentProductUnit = product.Unit;

        // Show the product's stored prices as-is. RecalculatePrices (MRP/margin driven) must not run
        // here, or it would silently replace the stored wholesale/credit rates with derived values.
        _mappingProduct = true;
        EntryGstPercent    = product.GstPercent;
        EntryRate          = product.PurchaseRate;  // last pre-GST purchase rate (0 when never purchased)
        EntryMrp           = product.Mrp;
        EntryRetailRate    = product.RetailRate;
        EntryWholesaleRate = product.WholesaleRate;
        EntryCreditRate    = product.CreditRate > 0 ? product.CreditRate : Math.Round(product.RetailRate * 0.97m, 2);
        EntryDiscountPercent = 0;
        EntryDiscountAmount  = 0;
        
        if (product.Mrp > 0 && product.RetailRate > 0 && product.Mrp >= product.RetailRate)
        {
            EntryMarginPercent = Math.Round((1m - (product.RetailRate / product.Mrp)) * 100m, 2);
        }
        else
        {
            EntryMarginPercent = 0;
        }

        _mappingProduct = false;

        EntryQty    = 1;
        EntryFreeQty = 0;
        SelectedProductDisplay = $"{product.Name}  [{product.Unit}]";
        SetStatus(string.Empty);
    }

    // ═══════════════════════════════════════════════════════════════
    // ENTRY ROW — rate sync
    // ═══════════════════════════════════════════════════════════════

    partial void OnEntryRateChanged(decimal value)
    {
        if (_syncingEntryRate) return;
        // When user types taxable rate → auto-compute RateWithGst
        decimal gstFactor = 1m + EntryGstPercent / 100m;
        decimal discAmt   = Math.Round(value * EntryDiscountPercent / 100m, 4);
        decimal effRate   = value - discAmt;
        _syncingEntryRate = true;
        EntryRateWithGst = Math.Round(effRate * gstFactor, 2);
        _syncingEntryRate = false;
    }

    partial void OnEntryGstPercentChanged(decimal value)
    {
        if (_syncingEntryRate) return;
        decimal gstFactor = 1m + value / 100m;
        decimal discAmt   = Math.Round(EntryRate * EntryDiscountPercent / 100m, 4);
        decimal effRate   = EntryRate - discAmt;
        _syncingEntryRate = true;
        EntryRateWithGst = Math.Round(effRate * gstFactor, 2);
        _syncingEntryRate = false;
    }

    partial void OnEntryDiscountPercentChanged(decimal value)
    {
        if (_syncingEntryRate) return;
        decimal gstFactor = 1m + EntryGstPercent / 100m;
        decimal discAmt   = Math.Round(EntryRate * value / 100m, 4);
        decimal effRate   = EntryRate - discAmt;
        _syncingEntryRate = true;
        EntryRateWithGst = Math.Round(effRate * gstFactor, 2);
        EntryDiscountAmount = Math.Round(discAmt * EntryQty, 2);
        _syncingEntryRate = false;
    }

    partial void OnEntryDiscountAmountChanged(decimal value)
    {
        if (_syncingEntryRate || EntryRate <= 0) return;
        decimal discPerUnit = EntryQty > 0 ? value / EntryQty : 0;
        _syncingEntryRate = true;
        EntryDiscountPercent = Math.Round(discPerUnit / EntryRate * 100m, 4);
        decimal gstFactor = 1m + EntryGstPercent / 100m;
        EntryRateWithGst = Math.Round((EntryRate - discPerUnit) * gstFactor, 2);
        _syncingEntryRate = false;
    }

    partial void OnEntryMarginPercentChanged(decimal value) => RecalculatePrices();

    partial void OnEntryMrpChanged(decimal value) => RecalculatePrices();

    private void RecalculatePrices()
    {
        if (_mappingProduct || EntryMrp <= 0 || EntryMarginPercent <= 0) return;
        EntryRetailRate    = Math.Round(EntryMrp * (1m - EntryMarginPercent / 100m), 2);
        EntryWholesaleRate = Math.Round(EntryRetailRate * 0.95m, 2);
        EntryCreditRate    = Math.Round(EntryRetailRate * 0.97m, 2);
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

    partial void OnPurchaseSourceChanged(string value)
    {
        // Intra-branch transfer (source = a store/warehouse) → always within state
        _gstStateType = string.Equals(value, "External Supplier", StringComparison.OrdinalIgnoreCase)
            ? _selectedSupplierStateType
            : "Within State";
        if (InvoiceItems.Count > 0) RecalculateTotals();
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

        AddCurrentEntryToGrid();

        RecalculateTotals();
        ResetEntryFields();
        SetStatus(string.Empty);
        FocusBarcodeRequested?.Invoke();
    }

    /// <summary>Adds (or merges into the existing line for the same product) the entry row. Caller recalculates totals.</summary>
    private void AddCurrentEntryToGrid()
    {
        var existing = InvoiceItems.FirstOrDefault(i => i.ProductId == _currentProductId);
        if (existing != null)
            UpdateExistingItem(existing, existing.Qty + EntryQty);
        else
            InvoiceItems.Add(BuildNewItem());
    }

    private PurchaseInvoiceItem BuildNewItem()
    {
        decimal gstFactor    = 1m + EntryGstPercent / 100m;
        decimal discPerUnit  = Math.Round(EntryRate * EntryDiscountPercent / 100m, 4);
        decimal effTaxable   = EntryRate - discPerUnit;
        decimal rateWithGst  = Math.Round(effTaxable * gstFactor, 2);
        decimal totalTaxable = Math.Round(effTaxable * EntryQty, 2);
        decimal totalAmount  = Math.Round(rateWithGst * EntryQty, 2);
        decimal discAmt      = Math.Round(discPerUnit * EntryQty, 2);

        return new PurchaseInvoiceItem
        {
            No               = InvoiceItems.Count + 1,
            ProductId        = _currentProductId,
            ProductName      = _currentProductName,
            Unit             = _currentProductUnit,
            Qty              = EntryQty,
            FreeQty          = EntryFreeQty,
            Mrp              = EntryMrp,
            DiscountPercent  = EntryDiscountPercent,
            DiscountAmount   = discAmt,
            GrossRate        = EntryRate,
            TaxableRate      = effTaxable,
            GstPercent       = EntryGstPercent,
            RateWithGst      = rateWithGst,
            RetailRate       = EntryRetailRate,
            WholesaleRate    = EntryWholesaleRate,
            CreditRate       = EntryCreditRate,
            MarginPercent    = EntryMarginPercent,
            TotalTaxable     = totalTaxable,
            TotalAmount      = totalAmount,
        };
    }

    private static void UpdateExistingItem(PurchaseInvoiceItem item, decimal newQty)
    {
        item.Qty         = newQty;
        item.TotalTaxable = Math.Round(item.TaxableRate * newQty, 2);
        item.TotalAmount  = Math.Round(item.RateWithGst * newQty, 2);
        // Discount applies to the gross (entered) rate, not the already-discounted taxable rate.
        var gross = item.GrossRate > 0 ? item.GrossRate : item.TaxableRate;
        item.DiscountAmount = Math.Round(gross * item.DiscountPercent / 100m * newQty, 2);
    }

    // ═══════════════════════════════════════════════════════════════
    // REMOVE / EDIT SELECTED
    // ═══════════════════════════════════════════════════════════════

    [RelayCommand]
    public void RemoveItem(PurchaseInvoiceItem item)
    {
        InvoiceItems.Remove(item);
        RenumberItems();
        RecalculateTotals();
    }

    [RelayCommand]
    public void RemoveSelectedItem()
    {
        if (SelectedInvoiceItem != null) RemoveItem(SelectedInvoiceItem);
    }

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

    private void LoadItemIntoEntry(PurchaseInvoiceItem item)
    {
        _currentProductId   = item.ProductId;
        _currentProductName = item.ProductName;
        _currentProductUnit = item.Unit;

        EntryGstPercent      = item.GstPercent;
        EntryRate            = item.GrossRate > 0 ? item.GrossRate : item.TaxableRate;
        EntryDiscountPercent = item.DiscountPercent;
        EntryQty             = item.Qty;
        EntryFreeQty         = item.FreeQty;
        EntryMrp             = item.Mrp;
        EntryRetailRate      = item.RetailRate;
        EntryWholesaleRate   = item.WholesaleRate;
        EntryCreditRate      = item.CreditRate;
        EntryMarginPercent   = item.MarginPercent;
        SelectedProductDisplay = $"{item.ProductName}  [{item.Unit}]";
        SetStatus(string.Empty);
    }

    private void RenumberItems()
    {
        for (int i = 0; i < InvoiceItems.Count; i++)
            InvoiceItems[i].No = i + 1;
    }

    // ═══════════════════════════════════════════════════════════════
    // TOTALS
    // ═══════════════════════════════════════════════════════════════

    private void RecalculateTotals()
    {
        decimal qty         = InvoiceItems.Sum(i => i.Qty);
        decimal taxable     = InvoiceItems.Sum(i => i.TotalTaxable);
        decimal subTotal    = InvoiceItems.Sum(i => i.TotalAmount);
        decimal gstTotal    = subTotal - taxable;
        decimal lineDiscAmt = LineDiscountAmount;

        if (_gstStateType == "Within State")
        {
            Cgst = Math.Round(gstTotal / 2m, 2);
            Sgst = Math.Round(gstTotal / 2m, 2);
            Igst = 0;
        }
        else
        {
            Cgst = 0;
            Sgst = 0;
            Igst = Math.Round(gstTotal, 2);
        }

        decimal afterLineDisc = subTotal - lineDiscAmt;
        decimal beforeRound   = afterLineDisc + FreightCharges;
        decimal rounded       = Math.Round(beforeRound);
        decimal roundOff      = Math.Round(rounded - beforeRound, 2);

        TotalQty      = qty;
        WithtaxAmount = subTotal;
        TaxableAmount = Math.Round(taxable, 2);
        TotalDiscount = lineDiscAmt;
        RoundOff      = roundOff;
        GrandTotal    = rounded;
    }

    // ═══════════════════════════════════════════════════════════════
    // SAVE
    // ═══════════════════════════════════════════════════════════════

    private bool CanSave() => !IsViewMode;

    partial void OnIsViewModeChanged(bool value)
    {
        SaveAndPrintCommand.NotifyCanExecuteChanged();
        SaveCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    public async Task SaveAndPrintAsync() => await SaveCoreAsync(triggerPrint: true);

    [RelayCommand(CanExecute = nameof(CanSave))]
    public async Task SaveAsync() => await SaveCoreAsync();

    private Task SaveCoreAsync(bool triggerPrint = false)
        => RunExclusiveAsync(() => PostPurchaseAsync(triggerPrint));

    private async Task PostPurchaseAsync(bool triggerPrint)
    {
        if (IsViewMode)
        {
            MessageBox.Show(
                $"Bill {BillNo} is already saved and open in view mode — items can't be edited here.\n" +
                "Click \"Reset Bill\" to start a new entry, or use Purchase Return to correct this bill.",
                "Existing bill", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (InvoiceItems.Count == 0)
        {
            MessageBox.Show("Add at least one product before saving.", "Validation",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // External purchases must reference a registered supplier party — free-text names are no longer accepted.
        var isExternal = !string.Equals(PurchaseSource, "Warehouse", StringComparison.OrdinalIgnoreCase);
        if (isExternal && string.IsNullOrEmpty(_selectedSupplierId))
        {
            MessageBox.Show(
                "Select a registered supplier from the list before saving.\n" +
                "Type the name and pick a suggestion, or add the supplier in the Parties screen first.",
                "Supplier required", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // Pay-supplier split (Cash / UPI / Credit). Warehouse-source purchases move stock inside the
        // business and owe no supplier, so they skip it. Cancelling the dialog cancels the save.
        PaymentSplitResult? payment = null;
        if (isExternal && GrandTotal > 0m && ShowPaymentSplitDialog is { } showDialog)
        {
            payment = showDialog(GrandTotal, false);
            if (payment == null) { ReleaseViewModeAfterFailedSave(); return; }
        }

        SetBusy(true, "Saving purchase…");
        try
        {
            var request = BuildCreateRequest(payment);
            var result  = await _purchaseService.CreateAsync(request);
            if (result.Success)
            {
                var savedBillNo = result.Data?.BillNo ?? BillNo;

                // Snapshot print data before ResetBillAsync clears everything
                PurchasePrintData? printData = triggerPrint ? BuildPrintData(savedBillNo, DescribeTender(payment)) : null;

                SetStatus($"Purchase {savedBillNo} saved.");
                await ResetBillAsync();

                // Refresh right-panel list so the new bill shows immediately.
                if (IsPastBillsPanelVisible)
                    await LoadTodayPurchasesAsync();

                if (printData != null)
                    PrintRequested?.Invoke(printData, triggerPrint);
            }
            else { ReleaseViewModeAfterFailedSave(); SetError(result.Message); }
        }
        catch (Exception ex) { ReleaseViewModeAfterFailedSave(); SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    // A failed/blocked save must never leave the screen locked in "already saved" view mode:
    // only a bill genuinely loaded from the past-bills list stays read-only.
    private void ReleaseViewModeAfterFailedSave()
    {
        if (_loadedPurchaseId == null) IsViewMode = false;
    }

    /// <summary>Short bill-type text for the print: the actual payment outcome, else the dropdown value.</summary>
    private string DescribeTender(PaymentSplitResult? payment)
    {
        if (payment == null) return BillType;
        bool cash = payment.CashAmount > 0m, bank = payment.BankAmount > 0m, credit = payment.CreditAmount > 0m;
        if (!cash && !bank) return "Credit";
        if (credit)         return "Part-paid";
        if (cash && bank)   return "Cash+UPI";
        return cash ? "Cash" : "UPI";
    }

    /// <summary>
    /// Maps the dialog result to supplier-payment legs: one per non-zero Cash / UPI tender (with its
    /// account). The Credit remainder is not a leg: it stays payable to the supplier on the server.
    /// </summary>
    private static List<PurchasePaymentSplit> BuildPaymentLegs(PaymentSplitResult payment)
    {
        var legs = new List<PurchasePaymentSplit>();
        if (payment.CashAmount > 0m)
            legs.Add(new PurchasePaymentSplit { Method = "cash", Amount = payment.CashAmount, AccountId = payment.CashAccountId });
        if (payment.BankAmount > 0m)
            legs.Add(new PurchasePaymentSplit { Method = BankLegMethod(payment), Amount = payment.BankAmount, AccountId = payment.BankAccountId });
        return legs;
    }

    /// <summary>"bank" when the chosen account is a bank account, else "upi" (also the default when none was picked).</summary>
    private static string BankLegMethod(PaymentSplitResult payment) =>
        string.Equals(payment.BankAccountType, "bank", StringComparison.OrdinalIgnoreCase) ? "bank" : "upi";

    /// <summary>Leg tender -> the legacy single `paymentMethod` enum (it has no "bank"; NEFT is its bank rail).</summary>
    private static string ToLegacyMethod(string legMethod) => legMethod == "bank" ? "neft" : legMethod;

    private PurchasePrintData BuildPrintData(string billNo, string? billTypeLabel = null) => new()
    {
        FirmName        = "Perfect Wholesaler",
        BillNo          = billNo,
        BillDate        = BillDate,
        BillType        = billTypeLabel ?? BillType,
        StateType       = _gstStateType,
        SupplierName    = SupplierEnglishName,
        SupplierAddress = SupplierAddress,
        SupplierMobile  = SupplierMobile,
        SupplierGstin   = SupplierGstin,
        RefBillPerson   = RefBillPerson,
        RefBillNo       = RefBillNo,
        Items           = InvoiceItems.ToList(),
        TaxableAmount   = TaxableAmount,
        Sgst            = Sgst,
        Igst            = Igst,
        TotalDiscount   = TotalDiscount,
        FreightCharges  = FreightCharges,
        RoundOff        = RoundOff,
        GrandTotal      = GrandTotal,
        TotalQty        = TotalQty,
    };

    private CreatePurchaseRequest BuildCreateRequest(PaymentSplitResult? payment = null)
    {
        var source = string.Equals(PurchaseSource, "Warehouse", StringComparison.OrdinalIgnoreCase)
            ? "warehouse" : "external";

        // Dialog outcome wins over the Bill Type dropdown. Legacy `paymentMethod` follows the largest paid leg
        // when the bill is fully paid. A part-paid bill sends "credit" instead: an older server ignores
        // `paymentSplits` (unknown key) and would otherwise book the whole bill as paid by that one method.
        var legs = payment != null ? BuildPaymentLegs(payment) : null;
        bool fullyPaid = payment != null && payment.CreditAmount <= 0.005m;
        var paymentMethod = legs == null
            ? BillType.ToLowerInvariant()
            : legs.Count == 0 || !fullyPaid ? "credit" : ToLegacyMethod(legs.OrderByDescending(l => l.Amount).First().Method);

        return new CreatePurchaseRequest
        {
            SupplierId            = source == "external" ? _selectedSupplierId : null,
            SupplierName          = SupplierEnglishName?.Trim(),
            SupplierMarathiName   = SupplierMarathiName?.Trim(),
            SupplierAddress       = SupplierAddress?.Trim(),
            SupplierMobile        = SupplierMobile?.Trim(),
            SupplierGstin         = SupplierGstin?.Trim(),
            ReferenceNumber       = BillNo,
            BillDate              = BillDate.ToString("yyyy-MM-ddTHH:mm:ss"),
            PaymentMethod         = paymentMethod,
            PaymentSplits         = legs,
            StoreId               = _selectedStoreId,
            Source                = source,
            GstStateType          = _gstStateType,
            RefBillPerson         = RefBillPerson?.Trim(),
            RefBillNo             = RefBillNo?.Trim(),
            OverallDiscountPercent = LineDiscountPercent,
            OverallDiscountAmount  = LineDiscountAmount,
            FreightCharges        = FreightCharges,
            Items                 = InvoiceItems.Select(i => new CreatePurchaseItemRequest
            {
                ProductId       = i.ProductId,
                Qty             = i.Qty,
                FreeQty         = i.FreeQty,
                // GROSS rate: the server applies DiscountPercent itself, so sending the
                // already-discounted rate here would discount the line twice.
                RateWithoutGST  = i.GrossRate > 0 ? i.GrossRate : i.TaxableRate,
                Mrp             = i.Mrp,
                GstPercent      = i.GstPercent,
                DiscountPercent = i.DiscountPercent,
                RetailRate      = i.RetailRate,
                WholesaleRate   = i.WholesaleRate,
            }).ToList(),
        };
    }

    // ═══════════════════════════════════════════════════════════════
    // RESET BILL
    // ═══════════════════════════════════════════════════════════════

    /// <summary>User-initiated Reset Bill: asks before discarding a bill that already has lines.</summary>
    [RelayCommand]
    public async Task ConfirmResetBillAsync()
    {
        if (InvoiceItems.Count > 0 && !IsViewMode)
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
        _loadedPurchaseId = null;
        IsViewMode        = false;

        InvoiceItems.Clear();
        SupplierEnglishName = string.Empty;
        SupplierMarathiName = string.Empty;
        SupplierAddress     = string.Empty;
        SupplierMobile      = string.Empty;
        SupplierGstin       = string.Empty;
        RefBillPerson       = string.Empty;
        RefBillNo           = string.Empty;
        LineDiscountPercent = 0;
        LineDiscountAmount  = 0;
        FreightCharges      = 0;
        BillType                   = "Credit";
        PurchaseSource             = "External Supplier";
        _gstStateType              = "Within State";
        _selectedSupplierStateType = "Within State";
        _selectedSupplierId        = null;
        ResetEntryFields();
        RecalculateTotals();
        try
        {
            BillNo = await _purchaseService.GetNextBillNoAsync();
            if (string.IsNullOrEmpty(BillNo))
                BillNo = $"PUR-{POS.Client.Helpers.IstDateTime.Instant:yyyyMMdd}-001";
        }
        catch { BillNo = $"PUR-{POS.Client.Helpers.IstDateTime.Instant:yyyyMMdd}-001"; }
    }

    // ═══════════════════════════════════════════════════════════════
    // SUPPLIER COMMANDS
    // ═══════════════════════════════════════════════════════════════

    [RelayCommand]
    public void ClearSupplier()
    {
        SupplierEnglishName = string.Empty;
        SupplierMarathiName = string.Empty;
        SupplierAddress     = string.Empty;
        SupplierMobile      = string.Empty;
        SupplierGstin       = string.Empty;
        _selectedSupplierId = null;
    }

    [RelayCommand]
    public async Task SearchSupplierListAsync()
    {
        try
        {
            var results = await _purchaseService.SearchSuppliersAsync(SupplierEnglishName?.Trim() ?? string.Empty);
            SupplierSuggestions.Clear();
            foreach (var s in results) SupplierSuggestions.Add(s);
            // Open the list so the click gives visible feedback (it used to fill it silently).
            IsSupplierDropdownOpen = SupplierSuggestions.Count > 0;
            if (SupplierSuggestions.Count == 0)
                DialogService.Info("No suppliers found.", "User List");
        }
        catch (Exception ex)
        {
            SupplierSuggestions.Clear();
            DialogService.Error($"Could not load the supplier list: {ex.Message}", "User List");
        }
    }

    [RelayCommand]
    public void SelectSupplier(Supplier supplier)
    {
        _suppressSupplierSearch    = true;
        _selectedSupplierId        = supplier.Id;
        SupplierEnglishName        = supplier.EnglishName;
        SupplierMarathiName        = supplier.MarathiName;
        SupplierAddress            = supplier.Address;
        SupplierMobile             = supplier.Mobile;
        SupplierGstin              = supplier.Gstin;
        _selectedSupplierStateType = supplier.StateType;
        _gstStateType              = PurchaseSource == "External Supplier" ? supplier.StateType : "Within State";
        if (InvoiceItems.Count > 0) RecalculateTotals();
        SupplierSuggestions.Clear();
        IsSupplierDropdownOpen  = false;
        _suppressSupplierSearch = false;
    }

    [RelayCommand]
    public void OpenPurchaseReturn() => _navigationService.NavigateTo("PurchaseReturn");

    // ═══════════════════════════════════════════════════════════════
    // BULK IMPORT FROM EXCEL (parsing/validation lives in IPurchaseExcelImportService)
    // ═══════════════════════════════════════════════════════════════

    private const string ImportDialogTitle = "Import from Excel";

    /// <summary>Import / template buttons are shown only to users who may create purchases (super admin bypasses).</summary>
    public bool CanImportFromExcel => _permissions.CanCreate(AppModules.Purchases);

    [RelayCommand]
    public void DownloadImportTemplate()
    {
        if (!CanImportFromExcel) return;

        var path = DialogService.PickSaveFile("Save purchase import template",
            PurchaseImportColumns.ExcelFilter, PurchaseImportColumns.TemplateFileName);
        if (path == null) return;

        try
        {
            _importService.WriteTemplate(path);
            DialogService.Info($"Template saved to:\n{path}", ImportDialogTitle);
        }
        catch (Exception ex) { DialogService.Error($"Could not save the template: {ex.Message}", ImportDialogTitle); }
    }

    [RelayCommand]
    public Task ImportFromExcelAsync() => RunExclusiveAsync(ImportFromExcelCoreAsync);

    private async Task ImportFromExcelCoreAsync()
    {
        if (!CanImportFromExcel) return;
        if (IsViewMode)
        {
            DialogService.Warning("This bill is already saved and open in view mode. Click \"Reset Bill\" to start a new entry first.", ImportDialogTitle);
            return;
        }

        var path = DialogService.PickOpenFile("Select purchase Excel file", PurchaseImportColumns.ExcelFilter);
        if (path == null) return;

        SetBusy(true, "Reading Excel file…");
        try
        {
            var result = await _importService.ReadAsync(path);

            foreach (var line in result.Lines)
            {
                ApplyImportLineToEntry(line);
                AddCurrentEntryToGrid();
            }
            if (result.Lines.Count > 0)
            {
                RecalculateTotals();
                ResetEntryFields();
            }

            SetBusy(false, string.Empty);
            var summary = PurchaseImportSummary.Format(result);
            if (result.SkippedCount > 0 || result.ImportedCount == 0) DialogService.Warning(summary, ImportDialogTitle);
            else DialogService.Info(summary, ImportDialogTitle);
        }
        catch (InvalidDataException ex) { SetBusy(false, string.Empty); DialogService.Error(ex.Message, ImportDialogTitle); }
        catch (Exception ex) { SetBusy(false, string.Empty); DialogService.Error($"Import failed: {ex.Message}", ImportDialogTitle); }
    }

    /// <summary>Loads the product's stored prices into the entry row, then overlays the values given in the sheet.</summary>
    private void ApplyImportLineToEntry(PurchaseImportLine line)
    {
        var row = line.Row;
        MapProductToEntryRow(line.Product);

        EntryQty     = row.Quantity;
        EntryFreeQty = row.FreeQuantity ?? 0;
        if (row.GstPercent.HasValue) EntryGstPercent = row.GstPercent.Value;
        EntryRate            = row.PurchaseRate;
        EntryDiscountPercent = row.DiscountPercent ?? 0;
        if (row.Mrp.HasValue) EntryMrp = row.Mrp.Value;   // same MRP->retail/wholesale recalculation as manual entry

        // Explicit sheet rates win over derived ones, so apply them without triggering the MRP recalculation.
        _mappingProduct = true;
        if (row.RetailRate.HasValue)    EntryRetailRate    = row.RetailRate.Value;
        if (row.WholesaleRate.HasValue) EntryWholesaleRate = row.WholesaleRate.Value;
        _mappingProduct = false;
    }

    [RelayCommand]
    public void ToggleBillType()
    {
        var idx = BillTypes.IndexOf(BillType);
        BillType = BillTypes[(idx + 1) % BillTypes.Count];
    }

    // ═══════════════════════════════════════════════════════════════
    // HELPERS
    // ═══════════════════════════════════════════════════════════════

    private void ResetEntryFields()
    {
        _currentProductId    = string.Empty;
        _currentProductName  = string.Empty;
        _currentProductUnit  = string.Empty;
        SelectedProductDisplay = string.Empty;
        ProductSearch          = string.Empty;
        EntryQty               = 1;
        EntryFreeQty           = 0;
        EntryRate              = 0;
        EntryRateWithGst       = 0;
        EntryGstPercent        = 0;
        EntryDiscountPercent   = 0;
        EntryDiscountAmount    = 0;
        EntryMarginPercent     = 0;
        EntryMrp               = 0;
        EntryRetailRate        = 0;
        EntryWholesaleRate     = 0;
        EntryCreditRate        = 0;
    }

    private void SetStatus(string msg) => StatusMessage = msg;

    // ═══════════════════════════════════════════════════════════════
    // TODAY'S PURCHASES PANEL
    // ═══════════════════════════════════════════════════════════════

    partial void OnIsPastBillsPanelVisibleChanged(bool value)
    {
        if (value) _ = LoadTodayPurchasesAsync();
    }

    partial void OnFilterBillNoChanged(string value)   => ApplyTodayFilter();
    partial void OnFilterAmountChanged(string value)   => ApplyTodayFilter();
    partial void OnFilterTextChanged(string value)     => ApplyTodayFilter();
    partial void OnFilterAnyChanged(string value)      => ApplyTodayFilter();
    partial void OnShowCreditOnlyChanged(bool value)   => ApplyTodayFilter();

    [RelayCommand]
    public void TogglePastBillsPanel() => IsPastBillsPanelVisible = !IsPastBillsPanelVisible;

    [RelayCommand]
    public async Task RefreshTodayPurchasesAsync() => await LoadTodayPurchasesAsync();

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

    private async Task LoadTodayPurchasesAsync()
    {
        IsTodayPurchasesLoading = true;
        try
        {
            var today  = POS.Client.Helpers.IstDateTime.Today;
            var result = await _purchaseService.GetAllAsync(today, today, page: 1, pageSize: 200);
            _allTodayPurchases.Clear();
            _allTodayPurchases.AddRange(result.Items.OrderByDescending(p => p.BillDate));
            TodayBillCount  = _allTodayPurchases.Count;
            TodayGrandTotal = _allTodayPurchases.Sum(p => p.GrandTotal);
            ApplyTodayFilter();
        }
        catch { }
        finally { IsTodayPurchasesLoading = false; }
    }

    private void ApplyTodayFilter()
    {
        const StringComparison ci = StringComparison.OrdinalIgnoreCase;
        IEnumerable<PurchaseInvoice> q = _allTodayPurchases;

        if (ShowCreditOnly)
            q = q.Where(p => string.Equals(p.BillType, "Credit", ci) || string.Equals(p.BillType, "Part-paid", ci));

        if (!string.IsNullOrWhiteSpace(FilterBillNo))
            q = q.Where(p => p.BillNo.Contains(FilterBillNo.Trim(), ci));

        if (!string.IsNullOrWhiteSpace(FilterAmount))
        {
            var amt = FilterAmount.Trim();
            q = q.Where(p => p.GrandTotal.ToString("0.##").Contains(amt)
                           || p.GrandTotal.ToString("0").Contains(amt));
        }

        if (!string.IsNullOrWhiteSpace(FilterText))
        {
            var t = FilterText.Trim();
            q = q.Where(p => p.SupplierName.Contains(t, ci)
                           || p.BillDate.ToString("dd/MM/yy hh:mm tt").Contains(t, ci));
        }

        if (!string.IsNullOrWhiteSpace(FilterAny))
        {
            var a = FilterAny.Trim();
            q = q.Where(p => p.DisplayLine.Contains(a, ci));
        }

        TodayPurchases.Clear();
        foreach (var p in q) TodayPurchases.Add(p);
    }

    /// <summary>Raised when a saved (non-hold) purchase must open in the read-only viewer.</summary>
    public event Action<BillDetailDocument>? ViewBillRequested;

    [RelayCommand]
    public async Task LoadPurchaseAsync(PurchaseInvoice? purchase)
    {
        if (purchase == null || string.IsNullOrEmpty(purchase.Id)) return;

        SetBusy(true, "Loading bill…");
        try
        {
            // List rows carry no line items — pull the full detail by id.
            var full = await _purchaseService.GetByIdAsync(purchase.Id);
            if (full == null) { SetError("Bill not found."); return; }

            // Saved purchases are view + print only: open the read-only viewer and
            // leave the form untouched. Held drafts (if any) keep the load path below.
            if (!BillLifecycle.IsHold(full.Status))
            {
                ViewBillRequested?.Invoke(PurchaseBillDetailMapper.From(full));
                return;
            }

            _loadedPurchaseId = purchase.Id;
            IsViewMode        = true;

            SupplierEnglishName = full.SupplierName;
            SupplierMarathiName = full.SupplierMarathiName;
            SupplierAddress     = full.SupplierAddress;
            SupplierMobile      = full.SupplierMobile;
            SupplierGstin       = full.SupplierGstin;
            RefBillPerson       = full.RefBillPerson;
            RefBillNo           = full.RefBillNo;
            // "Part-paid" is a display-only label: the dropdown only offers Credit / Cash / UPI.
            BillType                   = BillTypes.Contains(full.BillType) ? full.BillType : "Credit";
            BillNo                     = full.BillNo;
            BillDate                   = full.BillDate;
            LineDiscountPercent        = full.LineDiscountPercent;
            LineDiscountAmount         = full.LineDiscountAmount;
            FreightCharges             = full.FreightCharges;
            _gstStateType              = full.StateType;
            _selectedSupplierStateType = full.StateType;

            InvoiceItems.Clear();
            int n = 1;
            foreach (var item in full.Items) { item.No = n++; InvoiceItems.Add(item); }

            RecalculateTotals();
            SetStatus($"Loaded purchase {full.BillNo}");
        }
        catch (Exception ex)
        {
            // Half-loaded bill: do not stay locked in view mode.
            _loadedPurchaseId = null;
            IsViewMode        = false;
            SetError(ex.Message);
        }
        finally { SetBusy(false, string.Empty); }
    }

    [RelayCommand]
    public async Task ReprintPurchaseAsync(PurchaseInvoice? purchase)
    {
        if (purchase == null || string.IsNullOrEmpty(purchase.Id)) return;
        
        SetBusy(true, "Loading bill for print…");
        try
        {
            var full = await _purchaseService.GetByIdAsync(purchase.Id);
            if (full == null)
            {
                SetError("Bill not found.");
                return;
            }

            var printData = new PurchasePrintData
            {
                FirmName        = "Perfect Wholesaler",
                BillNo          = full.BillNo,
                BillDate        = full.BillDate,
                BillType        = full.BillType,
                StateType       = full.StateType,
                SupplierName    = full.SupplierName,
                SupplierAddress = full.SupplierAddress,
                SupplierMobile  = full.SupplierMobile,
                SupplierGstin   = full.SupplierGstin,
                RefBillPerson   = full.RefBillPerson,
                RefBillNo       = full.RefBillNo,
                Items           = full.Items,
                TaxableAmount   = full.TaxableAmount,
                Sgst            = full.Sgst,
                Igst            = full.Igst,
                TotalDiscount   = full.TotalDiscount,
                FreightCharges  = full.FreightCharges,
                RoundOff        = full.RoundOff,
                GrandTotal      = full.GrandTotal,
                TotalQty        = full.Items.Sum(i => i.Qty),
            };
            PrintRequested?.Invoke(printData, false);
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
        finally
        {
            SetBusy(false, string.Empty);
        }
    }

    [RelayCommand]
    public async Task DeletePurchaseAsync(PurchaseInvoice? purchase)
    {
        if (purchase == null) return;
        var confirm = MessageBox.Show(
            $"Cancel purchase {purchase.BillNo}? This cannot be undone.",
            "Confirm Cancel", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes) return;
        SetStatus($"Purchase {purchase.BillNo} cancelled.");
        await LoadTodayPurchasesAsync();
    }
}
