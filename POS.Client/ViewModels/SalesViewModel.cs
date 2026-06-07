using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

public partial class SalesViewModel : BaseViewModel
{
    private readonly IAuthService    _authService;
    private readonly IProductService _productService;
    private readonly ICustomerService _customerService;
    private readonly ISalesService   _salesService;
    private readonly IStoreService   _storeService;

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
    [ObservableProperty] private DateTime  _billDate = DateTime.Now;
    [ObservableProperty] private string    _billType = "Cash";
    [ObservableProperty] private DateTime? _dueDate;
    [ObservableProperty] private bool      _isWholesale;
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
    private bool    _isLiveSearching;
    private bool    _syncingLineDiscount;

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
    [ObservableProperty] private string  _printerStatus     = "Connected";
    [ObservableProperty] private string  _internetStatus    = "Online";
    [ObservableProperty] private bool    _isTodaySalesLoading;
    [ObservableProperty] private int     _todayBillCount;
    [ObservableProperty] private decimal _todayGrandTotal;

    public ObservableCollection<SaleInvoiceItem>    InvoiceItems         { get; } = new();
    public ObservableCollection<Customer>           CustomerSuggestions  { get; } = new();
    public ObservableCollection<StoreProductLookup> ProductSearchResults { get; } = new();
    public ObservableCollection<SaleInvoice>        TodaySales           { get; } = new();
    public List<string> BillTypes { get; } = new() { "Cash", "Credit", "UPI", "Estimate" };

    private int? _selectedCustomerId;

    public SalesViewModel(
        IAuthService     authService,
        IProductService  productService,
        ICustomerService customerService,
        ISalesService    salesService,
        IStoreService    storeService)
    {
        _authService     = authService;
        _productService  = productService;
        _customerService = customerService;
        _salesService    = salesService;
        _storeService    = storeService;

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
            await LoadStoresAsync();
            BillNo = await _salesService.GetNextBillNoAsync();
            if (string.IsNullOrEmpty(BillNo))
                BillNo = $"SALE-{DateTime.Now:yyyyMMdd}-001";
            BillDate = DateTime.Now;
            ResetEntryFields();
        }
        catch
        {
            BillNo = $"SALE-{DateTime.Now:yyyyMMdd}-001";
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
            var sales = await _salesService.GetTodayListAsync();
            TodaySales.Clear();
            foreach (var s in sales.OrderByDescending(s => s.BillDate))
                TodaySales.Add(s);
            TodayBillCount  = TodaySales.Count;
            TodayGrandTotal = TodaySales.Sum(s => s.GrandTotal);
        }
        catch { /* silently ignore — panel shows empty state */ }
        finally { IsTodaySalesLoading = false; }
    }

    partial void OnIsPastBillsPanelVisibleChanged(bool value)
    {
        if (value) _ = LoadTodaySalesAsync();
    }

    private async Task LoadStoresAsync()
    {
        var user = _authService.CurrentUser;
        if (user == null) return;

        bool isSuperAdmin = string.Equals(user.Role, "super_admin", StringComparison.OrdinalIgnoreCase);

        if (isSuperAdmin)
        {
            var allStores = await _storeService.GetAllAsync();
            Stores = new ObservableCollection<Store>(allStores);
            SelectedStore = Stores.FirstOrDefault();
            StoreComboEnabled = true;
        }
        else
        {
            var store = new Store
            {
                Id       = user.StoreId ?? string.Empty,
                Name     = user.StoreName ?? user.FirmName,
                IsActive = true,
            };
            Stores = new ObservableCollection<Store> { store };
            SelectedStore = store;
            StoreComboEnabled = false;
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

        if (string.IsNullOrEmpty(SelectedStore?.Id))
        {
            SetStatus("Select a store first.");
            return;
        }

        // Dropdown already open: pick first result and add
        if (IsSearchDropdownOpen && ProductSearchResults.Count > 0)
        {
            SelectSearchResult(ProductSearchResults[0]);
            return;
        }

        SetBusy(true, "Searching…");
        try
        {
            StoreProductLookup? lookup;

            if (IsFullSearch)
            {
                var results = await _productService.SearchInStoreAsync(SelectedStore.Id, query, 10);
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
            else
            {
                lookup = await _productService.GetFromStoreByBarcodeAsync(SelectedStore.Id, query);
            }

            if (lookup?.Product == null)
            {
                SetStatus("Product not found in this store's inventory.");
                return;
            }

            // Single match — auto-add directly without pressing Add
            MapLookupToEntryRow(lookup);
            AddProduct();
        }
        catch (Exception ex)
        {
            SetStatus($"Search error: {ex.Message}");
        }
        finally { SetBusy(false, string.Empty); }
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

        EntryGstPercent = product.GstPercent;
        EntryRateWithGst = IsWholesale
            ? (pricing?.WholesaleRate ?? pricing?.RetailRate ?? 0)
            : (pricing?.RetailRate ?? 0);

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
        if (EntryRateWithGst > 0)
            EntryDiscountAmount = Math.Round(EntryRateWithGst * value / 100m, 2);
    }

    partial void OnEntryDiscountAmountChanged(decimal value)
    {
        if (EntryRateWithGst > 0)
            EntryDiscountPercent = Math.Round(value / EntryRateWithGst * 100m, 4);
    }

    partial void OnIsWholesaleChanged(bool value)
    {
        if (!string.IsNullOrEmpty(_currentProductId))
            _ = SearchProductAsync();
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

    partial void OnIsFullSearchChanged(bool _)
    {
        ProductSearchResults.Clear();
        IsSearchDropdownOpen = false;
    }

    private async Task LiveSearchAsync(string query)
    {
        if (_isLiveSearching) return;
        if (string.IsNullOrEmpty(SelectedStore?.Id)) return;
        _isLiveSearching = true;
        try
        {
            var results = await _productService.SearchInStoreAsync(SelectedStore.Id, query, 10);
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
    public void SelectSearchResult(StoreProductLookup lookup)
    {
        MapLookupToEntryRow(lookup);
        AddProduct();
        ProductSearchResults.Clear();
        IsSearchDropdownOpen = false;
    }

    partial void OnCustomerMobileChanged(string value)
    {
        // Strip non-digits (handles paste) and clamp to 10
        var digits = new string(value.Where(char.IsDigit).Take(10).ToArray());
        if (digits != value) { CustomerMobile = digits; return; }
        if (value.Length == 10)
            _ = LookupCustomerByMobileAsync(value);
    }

    private async Task LookupCustomerByMobileAsync(string mobile)
    {
        var customer = await _customerService.GetByMobileAsync(mobile);
        if (customer != null) PopulateCustomer(customer);
    }

    partial void OnReceivedAmountChanged(decimal value)
    {
        ReturnAmount = Math.Max(0, value - GrandTotal);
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
            SetStatus($"Insufficient stock. Available: {_currentAvailableQty}");
            return;
        }

        // Merge into existing row if same product
        var existing = InvoiceItems.FirstOrDefault(i => i.ProductId == _currentProductId);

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

        // User enters taxable (pre-GST) rate; Rate+GST is computed from it
        decimal taxableRate    = EntryRateWithGst;
        decimal rateWithGst    = Math.Round(taxableRate * gstFactor, 2);

        // Discount on taxable base; effective rates after discount
        decimal discAmtPerUnit = Math.Round(taxableRate * EntryDiscountPercent / 100m, 4);
        decimal effTaxable     = taxableRate - discAmtPerUnit;
        decimal effRateWithGst = Math.Round(effTaxable * gstFactor, 2);

        decimal totalTaxable   = Math.Round(effTaxable * EntryQty, 2);
        decimal gstAmount      = Math.Round(totalTaxable * EntryGstPercent / 100m, 2);
        decimal totalAmount    = Math.Round(totalTaxable + gstAmount, 2);
        decimal discAmt        = Math.Round(discAmtPerUnit * EntryQty, 2);

        // Disc% column = how much off MRP the customer pays (informational)
        decimal mrpDiscPct = _currentMrp > 0
            ? Math.Round((_currentMrp - effRateWithGst) / _currentMrp * 100m, 2) : 0;

        return new SaleInvoiceItem
        {
            No                 = InvoiceItems.Count + 1,
            ProductId          = _currentProductId,
            ProductName        = _currentProductName,
            Unit               = _currentProductUnit,
            Qty                = EntryQty,
            FreeQty            = EntryFreeQty,
            AvailableQty       = _currentAvailableQty,
            Mrp                = _currentMrp,
            DiscountPercent    = EntryDiscountPercent,  // user's extra sale discount
            DiscountAmount     = discAmt,               // extra discount amount
            MrpDiscountPercent = mrpDiscPct,            // (MRP - Rate+GST) / MRP × 100
            TaxableRate        = taxableRate,           // pre-GST rate entered by user
            GstPercent         = EntryGstPercent,
            RateWithGst        = effRateWithGst,        // effective rate incl GST (after extra discount)
            TotalTaxable       = totalTaxable,          // pre-GST base × qty
            TotalMrp           = Math.Round(_currentMrp * EntryQty, 2),
            TotalAmount        = totalAmount,           // TotalTaxable + GST = Rate+GST × qty
            GstAmount          = gstAmount,
            CgstAmount         = Math.Round(gstAmount / 2m, 2),
            SgstAmount         = Math.Round(gstAmount / 2m, 2),
        };
    }

    private static void UpdateExistingItem(SaleInvoiceItem item, decimal newQty)
    {
        item.Qty = newQty;
        decimal gstFactor      = 1m + item.GstPercent / 100m;
        decimal discAmtPerUnit = Math.Round(item.TaxableRate * item.DiscountPercent / 100m, 4);
        decimal effTaxable     = item.TaxableRate - discAmtPerUnit;
        decimal effRateWithGst = Math.Round(effTaxable * gstFactor, 2);

        item.TotalTaxable       = Math.Round(effTaxable * newQty, 2);
        item.TotalMrp           = Math.Round(item.Mrp * newQty, 2);
        item.GstAmount          = Math.Round(item.TotalTaxable * item.GstPercent / 100m, 2);
        item.CgstAmount         = Math.Round(item.GstAmount / 2m, 2);
        item.SgstAmount         = Math.Round(item.GstAmount / 2m, 2);
        item.TotalAmount        = Math.Round(item.TotalTaxable + item.GstAmount, 2);
        item.DiscountAmount     = Math.Round(discAmtPerUnit * newQty, 2);
        item.MrpDiscountPercent = item.Mrp > 0
            ? Math.Round((item.Mrp - effRateWithGst) / item.Mrp * 100m, 2) : 0;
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
    public event Action? FocusQtyRequested;
    public event Action? FocusRateRequested;
    public event Action<SalesPrintData>? PrintRequested;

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
        _currentProductId    = item.ProductId;
        _currentProductName  = item.ProductName;
        _currentProductUnit  = item.Unit;
        _currentAvailableQty = item.AvailableQty + item.Qty; // restore available qty
        _currentMrp          = item.Mrp;
        EntryGstPercent      = item.GstPercent;
        EntryRateWithGst     = item.TaxableRate;
        EntryDiscountPercent = item.DiscountPercent;  // restore extra sale discount
        EntryDiscountAmount  = Math.Round(item.TaxableRate * item.DiscountPercent / 100m, 2);
        EntryQty             = item.Qty;
        EntryFreeQty         = item.FreeQty;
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
        ReturnAmount  = Math.Max(0, ReceivedAmount - GrandTotal);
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
        if (string.IsNullOrEmpty(SelectedStore?.Id))
        {
            MessageBox.Show("Select a store first.", "Validation",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        SetBusy(true, "Saving invoice…");
        try
        {
            var request = BuildCreateRequest();
            var result  = await _salesService.CreateWithPayloadAsync(request);

            if (result.Success)
            {
                var savedBillNo = result.Data?.BillNo ?? BillNo;
                LastBillAmount  = GrandTotal;

                // Snapshot print data before ResetBillAsync clears everything
                SalesPrintData? printData = triggerPrint ? BuildPrintData(savedBillNo) : null;

                SetStatus($"Invoice saved. Bill No: {savedBillNo}");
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

    private SalesPrintData BuildPrintData(string billNo) => new SalesPrintData
    {
        FirmName        = SelectedStore?.Name ?? "Perfect Wholesaler",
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
        TotalDiscount   = TotalDiscount,
        FreightCharges  = FreightCharges,
        RoundOff        = RoundOff,
        GrandTotal      = GrandTotal,
        ReceivedAmount  = ReceivedAmount,
        ReturnAmount    = ReturnAmount,
        Narration       = Narration,
    };

    private CreateSaleRequest BuildCreateRequest()
    {
        string paymentMethod = BillType.ToLower() switch { "credit" => "credit", "upi" => "upi", _ => "cash" };

        decimal subTotal    = InvoiceItems.Sum(i => i.TotalAmount);
        decimal lineDiscAmt = LineDiscountAmount;

        return new CreateSaleRequest
        {
            StoreId             = SelectedStore?.Id,
            Customer            = new SaleCustomerPayload
            {
                Name    = CustomerEnglishName,
                Mobile  = CustomerMobile,
                Address = CustomerAddress,
                Gstin   = CustomerGstin,
            },
            CustomerMarathiName = CustomerMarathiName,
            CustomerAadhar      = CustomerAadhar,
            DueDate             = DueDate?.ToString("yyyy-MM-dd"),
            IsCredit            = IsCredit || BillType == "Credit",
            RefBillPerson       = RefBillPerson,
            RefBillNo           = RefBillNo,
            Narration           = Narration,
            FreightCharges      = FreightCharges,
            BillDate            = BillDate.ToString("yyyy-MM-ddTHH:mm:ss"),
            BillType            = BillType == "Estimate" ? "estimate" : "invoice",
            IsWholesale         = IsWholesale,
            IsOnline            = false,
            PaymentMethod       = paymentMethod,
            PaidAmount          = ReceivedAmount,
            Items = InvoiceItems.Select(item => new SaleItemPayload
            {
                ProductId       = item.ProductId,
                Qty             = item.Qty,
                FreeQty         = item.FreeQty,
                Rate            = item.TaxableRate,
                RetailRate      = item.RateWithGst,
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
        CustomerEnglishName = string.Empty;
        CustomerMarathiName = string.Empty;
        CustomerAddress     = string.Empty;
        CustomerMobile      = string.Empty;
        CustomerAadhar      = string.Empty;
        CustomerGstin       = string.Empty;
        RefBillPerson       = string.Empty;
        RefBillNo           = string.Empty;
        Narration           = string.Empty;
        ReceivedAmount      = 0;
        ReturnAmount        = 0;
        LineDiscountPercent = 0;
        LineDiscountAmount  = 0;
        FreightCharges      = 0;
        IsWholesale         = false;
        IsCredit            = false;
        BillType            = "Cash";
        DueDate             = null;
        _selectedCustomerId = null;
        BillDate            = DateTime.Now;
        ResetEntryFields();
        RecalculateTotals();
        try
        {
            BillNo = await _salesService.GetNextBillNoAsync();
            if (string.IsNullOrEmpty(BillNo))
                BillNo = $"SALE-{DateTime.Now:yyyyMMdd}-001";
        }
        catch { BillNo = $"SALE-{DateTime.Now:yyyyMMdd}-001"; }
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
        var results = await _customerService.SearchAsync(CustomerEnglishName);
        CustomerSuggestions.Clear();
        foreach (var c in results) CustomerSuggestions.Add(c);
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
    // HELPERS
    // ═══════════════════════════════════════════════════════════════

    private void ResetEntryFields()
    {
        _currentProductId    = string.Empty;
        _currentProductName  = string.Empty;
        _currentProductUnit  = string.Empty;
        _currentAvailableQty = 0;
        _currentMrp          = 0;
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
}
