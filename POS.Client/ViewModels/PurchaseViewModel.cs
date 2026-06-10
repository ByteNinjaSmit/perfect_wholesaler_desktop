using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

public partial class PurchaseViewModel : BaseViewModel
{
    private readonly IProductService  _productService;
    private readonly IPurchaseService _purchaseService;
    private readonly IAuthService     _authService;
    private readonly IStoreService    _storeService;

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
    [ObservableProperty] private DateTime _billDate = DateTime.Now;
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
    [ObservableProperty] private string  _entryBatch        = string.Empty;
    [ObservableProperty] private string  _entrySize         = string.Empty;
    [ObservableProperty] private string  _entryManufacturer = string.Empty;
    [ObservableProperty] private bool    _showDetails;
    [ObservableProperty] private string  _selectedProductDisplay = string.Empty;
    [ObservableProperty] private bool    _isSearchDropdownOpen;

    // ── Footer ────────────────────────────────────────────────────
    [ObservableProperty] private decimal _lineDiscountPercent;
    [ObservableProperty] private decimal _lineDiscountAmount;
    [ObservableProperty] private decimal _freightCharges;

    // ── Totals ────────────────────────────────────────────────────
    [ObservableProperty] private decimal _totalQty;
    [ObservableProperty] private decimal _withtaxAmount;
    [ObservableProperty] private decimal _taxableAmount;
    [ObservableProperty] private decimal _sgst;
    [ObservableProperty] private decimal _igst;
    [ObservableProperty] private decimal _totalDiscount;
    [ObservableProperty] private decimal _roundOff;
    [ObservableProperty] private decimal _grandTotal;

    // ── Selected grid row ─────────────────────────────────────────
    [ObservableProperty] private PurchaseInvoiceItem? _selectedInvoiceItem;

    // ── UI state ──────────────────────────────────────────────────
    [ObservableProperty] private string _printerStatus  = "Connected";
    [ObservableProperty] private string _pendingPayment = "0.00";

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
    private bool        _isLiveSearching;
    private bool        _syncingLineDiscount;
    private bool        _syncingEntryRate;
    private string?     _selectedSupplierId;
    private string?     _selectedStoreId;
    private List<Store> _storeList = new();

    public ObservableCollection<PurchaseInvoiceItem> InvoiceItems        { get; } = new();
    public ObservableCollection<Product>             ProductSearchResults { get; } = new();
    public ObservableCollection<Supplier>            SupplierSuggestions  { get; } = new();

    // ── Events for code-behind keyboard focus ─────────────────────
    public event Action? FocusBarcodeRequested;
    public event Action? FocusQtyRequested;
    public event Action? FocusRateRequested;
    public event Action<PurchasePrintData>? PrintRequested;

    public PurchaseViewModel(IProductService productService, IPurchaseService purchaseService,
                             IAuthService authService, IStoreService storeService)
    {
        _productService  = productService;
        _purchaseService = purchaseService;
        _authService     = authService;
        _storeService    = storeService;

        var user = authService.CurrentUser;
        IsSuperAdmin        = string.Equals(user?.Role, "super_admin", StringComparison.OrdinalIgnoreCase);
        PurchaseDestination = user?.StoreName ?? (IsSuperAdmin ? string.Empty : "Store");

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
            BillNo = await _purchaseService.GetNextBillNoAsync();
            if (string.IsNullOrEmpty(BillNo))
                BillNo = $"PUR-{DateTime.Now:yyyyMMdd}-001";
        }
        catch { BillNo = $"PUR-{DateTime.Now:yyyyMMdd}-001"; }
        BillDate = DateTime.Now;
        ResetEntryFields();
        await LoadPurchaseRoutingOptionsAsync();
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
                return;
            }

            MapProductToEntryRow(product);
        }
        catch (Exception ex) { SetStatus($"Search error: {ex.Message}"); }
        finally { SetBusy(false, string.Empty); }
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

    private async Task LiveSearchAsync(string query)
    {
        if (_isLiveSearching) return;
        _isLiveSearching = true;
        try
        {
            var results = await _productService.SearchAsync(query);
            if (ProductSearch?.Trim() == query.Trim())
            {
                ProductSearchResults.Clear();
                foreach (var r in results) ProductSearchResults.Add(r);
                IsSearchDropdownOpen = ProductSearchResults.Count > 0;
            }
        }
        catch { }
        finally { _isLiveSearching = false; }
    }

    [RelayCommand]
    public void SelectSearchResult(Product product)
    {
        MapProductToEntryRow(product);
        ProductSearchResults.Clear();
        IsSearchDropdownOpen = false;
    }

    private void MapProductToEntryRow(Product product)
    {
        _currentProductId   = product.Id.ToString();
        _currentProductName = product.Name;
        _currentProductUnit = product.Unit;

        EntryGstPercent    = product.GstPercent;
        EntryRate          = product.TaxableRate;   // pre-GST purchase rate from product master
        EntryMrp           = product.Mrp;
        EntryRetailRate    = product.RetailRate;
        EntryWholesaleRate = product.WholesaleRate;
        EntryCreditRate    = product.CreditRate;
        EntryBatch         = product.Batch;
        EntrySize          = product.Size;
        EntryManufacturer  = product.Manufacturer;
        EntryDiscountPercent = 0;
        EntryDiscountAmount  = 0;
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
        RecalculatePrices();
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
        if (EntryMrp <= 0 || EntryMarginPercent <= 0) return;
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

        var existing = InvoiceItems.FirstOrDefault(i => i.ProductId == _currentProductId);
        if (existing != null)
            UpdateExistingItem(existing, existing.Qty + EntryQty);
        else
            InvoiceItems.Add(BuildNewItem());

        RecalculateTotals();
        ResetEntryFields();
        SetStatus(string.Empty);
        FocusBarcodeRequested?.Invoke();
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
            Batch            = EntryBatch,
            Size             = EntrySize,
            Manufacturer     = EntryManufacturer,
            Qty              = EntryQty,
            FreeQty          = EntryFreeQty,
            Mrp              = EntryMrp,
            DiscountPercent  = EntryDiscountPercent,
            DiscountAmount   = discAmt,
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
        item.DiscountAmount = Math.Round(item.TaxableRate * item.DiscountPercent / 100m * newQty, 2);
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
        EntryRate            = item.TaxableRate;
        EntryDiscountPercent = item.DiscountPercent;
        EntryQty             = item.Qty;
        EntryFreeQty         = item.FreeQty;
        EntryMrp             = item.Mrp;
        EntryRetailRate      = item.RetailRate;
        EntryWholesaleRate   = item.WholesaleRate;
        EntryCreditRate      = item.CreditRate;
        EntryMarginPercent   = item.MarginPercent;
        EntryBatch           = item.Batch;
        EntrySize            = item.Size;
        EntryManufacturer    = item.Manufacturer;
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
            Sgst = Math.Round(gstTotal / 2m, 2);
            Igst = 0;
        }
        else
        {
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

    [RelayCommand]
    public async Task SaveAndPrintAsync() => await SaveCoreAsync(triggerPrint: true);

    [RelayCommand]
    public async Task SaveAsync() => await SaveCoreAsync();

    private async Task SaveCoreAsync(bool triggerPrint = false)
    {
        if (InvoiceItems.Count == 0)
        {
            MessageBox.Show("Add at least one product before saving.", "Validation",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        SetBusy(true, "Saving purchase…");
        try
        {
            var request = BuildCreateRequest();
            var result  = await _purchaseService.CreateAsync(request);
            if (result.Success)
            {
                var savedBillNo = result.Data?.BillNo ?? BillNo;

                // Snapshot print data before ResetBillAsync clears everything
                PurchasePrintData? printData = triggerPrint ? BuildPrintData(savedBillNo) : null;

                SetStatus($"Purchase {savedBillNo} saved.");
                await ResetBillAsync();

                if (printData != null)
                    PrintRequested?.Invoke(printData);
            }
            else { SetError(result.Message); }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    private PurchasePrintData BuildPrintData(string billNo) => new()
    {
        FirmName        = "Perfect Wholesaler",
        BillNo          = billNo,
        BillDate        = BillDate,
        BillType        = BillType,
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

    private CreatePurchaseRequest BuildCreateRequest()
    {
        var source = string.Equals(PurchaseSource, "Warehouse", StringComparison.OrdinalIgnoreCase)
            ? "warehouse" : "external";

        return new CreatePurchaseRequest
        {
            SupplierId      = source == "external" ? _selectedSupplierId : null,
            ReferenceNumber = BillNo,
            BillDate        = BillDate.ToString("yyyy-MM-ddTHH:mm:ss"),
            PaymentMethod   = BillType.ToLowerInvariant(),
            StoreId         = _selectedStoreId,
            Source          = source,
            Items           = InvoiceItems.Select(i => new CreatePurchaseItemRequest
            {
                ProductId       = i.ProductId,
                Qty             = i.Qty,
                RateWithoutGST  = i.TaxableRate,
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

    [RelayCommand]
    public async Task ResetBillAsync()
    {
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
                BillNo = $"PUR-{DateTime.Now:yyyyMMdd}-001";
        }
        catch { BillNo = $"PUR-{DateTime.Now:yyyyMMdd}-001"; }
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
        var results = await _purchaseService.SearchSuppliersAsync(SupplierEnglishName);
        SupplierSuggestions.Clear();
        foreach (var s in results) SupplierSuggestions.Add(s);
    }

    [RelayCommand]
    public void SelectSupplier(Supplier supplier)
    {
        _selectedSupplierId = supplier.Id;
        SupplierEnglishName = supplier.EnglishName;
        SupplierMarathiName = supplier.MarathiName;
        SupplierAddress     = supplier.Address;
        SupplierMobile      = supplier.Mobile;
        SupplierGstin       = supplier.Gstin;
        _selectedSupplierStateType = supplier.StateType;
        _gstStateType              = PurchaseSource == "External Supplier" ? supplier.StateType : "Within State";
        if (InvoiceItems.Count > 0) RecalculateTotals();
        SupplierSuggestions.Clear();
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
        EntryBatch             = string.Empty;
        EntrySize              = string.Empty;
        EntryManufacturer      = string.Empty;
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
            var today  = DateTime.Today;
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
            q = q.Where(p => string.Equals(p.BillType, "Credit", ci));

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

    [RelayCommand]
    public void LoadPurchase(PurchaseInvoice? purchase)
    {
        if (purchase == null) return;
        SupplierEnglishName = purchase.SupplierName;
        SupplierMarathiName = purchase.SupplierMarathiName;
        SupplierAddress     = purchase.SupplierAddress;
        SupplierMobile      = purchase.SupplierMobile;
        SupplierGstin       = purchase.SupplierGstin;
        RefBillPerson       = purchase.RefBillPerson;
        RefBillNo           = purchase.RefBillNo;
        BillType                   = purchase.BillType;
        BillNo                     = purchase.BillNo;
        BillDate                   = purchase.BillDate;
        _gstStateType              = purchase.StateType;
        _selectedSupplierStateType = purchase.StateType;
        InvoiceItems.Clear();
        int n = 1;
        foreach (var item in purchase.Items) { item.No = n++; InvoiceItems.Add(item); }
        RecalculateTotals();
        SetStatus($"Loaded purchase {purchase.BillNo}");
    }

    [RelayCommand]
    public void ReprintPurchase(PurchaseInvoice? purchase)
    {
        if (purchase == null) return;
        var printData = new PurchasePrintData
        {
            FirmName        = "Perfect Wholesaler",
            BillNo          = purchase.BillNo,
            BillDate        = purchase.BillDate,
            BillType        = purchase.BillType,
            StateType       = purchase.StateType,
            SupplierName    = purchase.SupplierName,
            SupplierAddress = purchase.SupplierAddress,
            SupplierMobile  = purchase.SupplierMobile,
            SupplierGstin   = purchase.SupplierGstin,
            RefBillPerson   = purchase.RefBillPerson,
            RefBillNo       = purchase.RefBillNo,
            Items           = purchase.Items,
            TaxableAmount   = purchase.TaxableAmount,
            Sgst            = purchase.Sgst,
            Igst            = purchase.Igst,
            TotalDiscount   = purchase.TotalDiscount,
            FreightCharges  = purchase.FreightCharges,
            RoundOff        = purchase.RoundOff,
            GrandTotal      = purchase.GrandTotal,
            TotalQty        = purchase.Items.Sum(i => i.Qty),
        };
        PrintRequested?.Invoke(printData);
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
