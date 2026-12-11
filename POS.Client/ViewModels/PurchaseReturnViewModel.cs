using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Models.BillDetail;
using POS.Client.Helpers;
using POS.Client.Helpers.BillDetail;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;

namespace POS.Client.ViewModels;

// ── Per-row observable model for the purchase-return grid ─────────────────────
public partial class PurchaseReturnItem : ObservableObject
{
    public int     No            { get; set; }
    public string  ProductId     { get; set; } = string.Empty;
    public string  ProductName   { get; set; } = string.Empty;
    public string  Unit          { get; set; } = string.Empty;
    public decimal PurchasedQty  { get; set; }
    public decimal ReturnedQty   { get; set; }
    public decimal RemainingQty  { get; set; }
    public decimal Rate          { get; set; }   // per-unit rate incl. GST (after discount)
    public decimal RateWithoutGst { get; set; }
    public decimal GstPercent    { get; set; }
    public decimal Mrp           { get; set; }
    public decimal DiscountPercent { get; set; }

    /// True for saved returns loaded in view/edit mode — qty is locked.
    public bool IsLocked { get; set; }

    [ObservableProperty] private decimal _returnQty;
    [ObservableProperty] private decimal _replacementQty;
    [ObservableProperty] private string  _reasonCode = "other";
    [ObservableProperty] private string  _itemNotes  = string.Empty;
    [ObservableProperty] private decimal _returnAmount;

    public event Action? Changed;

    partial void OnReturnQtyChanged(decimal value)
    {
        if (!IsLocked)
        {
            if (value < 0)            { ReturnQty = 0;            return; }
            if (value > RemainingQty) { ReturnQty = RemainingQty; return; }
            if (ReplacementQty > value) ReplacementQty = value;
        }
        ReturnAmount = Math.Round(Rate * ReturnQty, 2);
        Changed?.Invoke();
    }

    partial void OnReplacementQtyChanged(decimal value)
    {
        if (IsLocked) return;
        if (value < 0)         { ReplacementQty = 0;          return; }
        if (value > ReturnQty) { ReplacementQty = ReturnQty;  return; }
    }
}

// ── PurchaseReturnViewModel ───────────────────────────────────────────────────
public partial class PurchaseReturnViewModel : BaseViewModel, IExportableList
{
    private readonly IPurchaseReturnService _service;
    private readonly IPermissionService _permissions;
    private readonly ITabularExportService _exporter;

    // ── Live clock (header date + time, ticking each second) ──────────────────
    [ObservableProperty] private string _currentDateTime = POS.Client.Helpers.IstDateTime.Now.ToString("dd-MMM-yyyy  hh:mm:ss tt");

    // ── Reference search ──────────────────────────────────────────────────────
    [ObservableProperty] private string _searchQuery        = string.Empty;
    [ObservableProperty] private bool   _isSearchDropdownOpen;
    [ObservableProperty] private bool   _isSearching;
    public ObservableCollection<PurchaseForReturn> SearchResults { get; } = new();

    // ── Loaded original purchase header ───────────────────────────────────────
    [ObservableProperty] private bool    _isPurchaseLoaded;
    [ObservableProperty] private string  _originalPurchaseId = string.Empty;
    [ObservableProperty] private string  _originalBillNo     = string.Empty;
    [ObservableProperty] private string  _originalBillDate   = string.Empty;
    [ObservableProperty] private string  _supplierName       = string.Empty;
    [ObservableProperty] private string  _supplierMobile     = string.Empty;
    [ObservableProperty] private string  _supplierGstin      = string.Empty;
    [ObservableProperty] private string  _supplierAddress    = string.Empty;
    [ObservableProperty] private decimal _originalTotal;

    // ── Return config ─────────────────────────────────────────────────────────
    [ObservableProperty] private DateTime _returnDate      = POS.Client.Helpers.IstDateTime.Instant;
    [ObservableProperty] private string   _returnType      = "invoice";
    [ObservableProperty] private string   _returnCategory  = "partial_return";
    [ObservableProperty] private string   _headerReasonCode = "other";
    [ObservableProperty] private string   _reason          = string.Empty;
    [ObservableProperty] private string   _notes           = string.Empty;
    [ObservableProperty] private string   _referenceNumber = string.Empty;
    [ObservableProperty] private string   _settlementType  = "debit_note";
    [ObservableProperty] private decimal  _settlementAmount;
    private bool _settlementAmountTouched;

    // ── Totals ────────────────────────────────────────────────────────────────
    [ObservableProperty] private decimal _totalReturnQty;
    [ObservableProperty] private decimal _withtaxAmount;
    [ObservableProperty] private decimal _taxableAmount;
    [ObservableProperty] private decimal _sgst;
    [ObservableProperty] private decimal _cgst;
    [ObservableProperty] private decimal _roundOff;
    [ObservableProperty] private decimal _grandTotal;

    // ── Edit mode (saved return loaded) ───────────────────────────────────────
    [ObservableProperty] private bool   _isEditMode;
    [ObservableProperty] private string _editingReturnId = string.Empty;
    [ObservableProperty] private string _editingStatus   = string.Empty;

    // ── Right panel: Today's Purchase Returns ─────────────────────────────────
    [ObservableProperty] private bool    _isPastReturnsPanelVisible = true;
    [ObservableProperty] private bool    _isTodayReturnsLoading;
    [ObservableProperty] private int     _todayReturnCount;
    [ObservableProperty] private decimal _todayGrandTotal;
    [ObservableProperty] private string  _filterRef    = string.Empty;
    [ObservableProperty] private string  _filterAmount = string.Empty;
    [ObservableProperty] private string  _filterText   = string.Empty;

    private readonly List<PurchaseReturnListItem> _allTodayReturns = new();
    public ObservableCollection<PurchaseReturnListItem> TodayReturns { get; } = new();

    // ── Items grid ────────────────────────────────────────────────────────────
    public ObservableCollection<PurchaseReturnItem> ReturnItems { get; } = new();

    // ── Selected row (keyboard edit) ──────────────────────────────────────────
    [ObservableProperty] private PurchaseReturnItem? _selectedItem;

    // ── Option lists ──────────────────────────────────────────────────────────
    public List<string> ReturnTypes      { get; } = ["invoice", "estimated"];
    public List<string> ReturnCategories { get; } = ["full_return", "partial_return", "damaged", "wrong_item", "expired", "replacement", "rate_adjustment"];
    public List<string> ItemReasonCodes  { get; } = ["damaged", "wrong_item", "expired", "quality_issue", "replacement", "rate_difference", "other"];
    public List<string> SettlementTypes  { get; } = ["debit_note", "cash_refund", "bank_refund", "adjust_next", "replacement", "none"];

    // ── State flags ───────────────────────────────────────────────────────────
    private bool _isLoading;
    private CancellationTokenSource? _searchDebounce;

    // ── Events for view layer ─────────────────────────────────────────────────
    public event Action? FocusSearchRequested;
    public event Action<PurchaseReturnPrintData, bool>? PrintRequested;

    public PurchaseReturnViewModel(
        IPurchaseReturnService service,
        IPermissionService permissions,
        ITabularExportService exporter)
    {
        _service = service;
        _permissions = permissions;
        _exporter = exporter;

        var clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        clock.Tick += (_, _) =>
        {
            CurrentDateTime = POS.Client.Helpers.IstDateTime.Now.ToString("dd-MMM-yyyy  hh:mm:ss tt");
            // New return → return date+time tracks live now (like the purchase bill date).
            // Editing an existing return keeps the saved timestamp.
            if (!IsEditMode) ReturnDate = POS.Client.Helpers.IstDateTime.Instant;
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
        await LoadTodayReturnsAsync();
        FocusSearchRequested?.Invoke();
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // REFERENCE SEARCH (eligible purchases)
    // ═══════════════════════════════════════════════════════════════════════════
    partial void OnSearchQueryChanged(string value)
    {
        _searchDebounce?.Cancel();
        if (value.Trim().Length < 1)
        {
            SearchResults.Clear();
            IsSearchDropdownOpen = false;
            return;
        }
        _searchDebounce = new CancellationTokenSource();
        _ = LiveSearchAsync(value.Trim(), _searchDebounce.Token);
    }

    private async Task LiveSearchAsync(string query, CancellationToken ct)
    {
        try
        {
            await Task.Delay(180, ct);
            var results = await _service.GetEligiblePurchasesAsync(query, limit: 20);
            if (ct.IsCancellationRequested) return;
            SearchResults.Clear();
            foreach (var r in results) SearchResults.Add(r);
            IsSearchDropdownOpen = SearchResults.Count > 0;
        }
        catch (OperationCanceledException) { }
        catch { /* non-critical */ }
    }

    [RelayCommand]
    public async Task SearchAsync()
    {
        IsSearching = true;
        try
        {
            var results = await _service.GetEligiblePurchasesAsync(SearchQuery.Trim(), limit: 20);
            SearchResults.Clear();
            foreach (var r in results) SearchResults.Add(r);
            IsSearchDropdownOpen = SearchResults.Count > 0;
            if (SearchResults.Count == 0)
                SetStatus("No returnable purchases found for that reference.");
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { IsSearching = false; }
    }

    [RelayCommand]
    public async Task SelectPurchaseAsync(PurchaseForReturn? purchase)
    {
        if (purchase == null || string.IsNullOrEmpty(purchase.Id)) return;
        IsSearchDropdownOpen = false;
        SearchResults.Clear();
        SearchQuery = string.Empty;
        await LoadPurchaseAsync(purchase.Id);
    }

    [RelayCommand]
    public async Task LoadPurchaseAsync(string purchaseId)
    {
        if (string.IsNullOrEmpty(purchaseId)) return;

        SetBusy(true, "Loading purchase…");
        try
        {
            var purchase = await _service.GetPurchaseForReturnAsync(purchaseId);
            if (purchase == null) { SetError("Purchase not found."); return; }
            if (string.Equals(purchase.Status, "cancelled", StringComparison.OrdinalIgnoreCase))
            { SetError("This purchase has been cancelled and cannot be returned."); return; }

            ResetForm();

            OriginalPurchaseId = purchase.Id;
            OriginalBillNo     = purchase.ReferenceNumber;
            OriginalBillDate   = purchase.BillDate.ToString("dd/MM/yyyy");
            SupplierName       = purchase.SupplierName;
            SupplierMobile     = purchase.SupplierMobile;
            SupplierGstin      = purchase.SupplierGstin;
            SupplierAddress    = purchase.SupplierAddress;
            OriginalTotal      = purchase.Summary.FinalAmount;
            IsPurchaseLoaded   = true;

            _isLoading = true;
            int no = 1;
            foreach (var it in purchase.Items)
            {
                if (it.RemainingQty <= 0) continue;
                var row = new PurchaseReturnItem
                {
                    No             = no++,
                    ProductId      = it.Product?.Id   ?? string.Empty,
                    ProductName    = it.Product?.Name ?? string.Empty,
                    Unit           = it.Product?.Unit ?? string.Empty,
                    PurchasedQty   = it.Qty,
                    ReturnedQty    = it.ReturnedQty,
                    RemainingQty   = it.RemainingQty,
                    // per-unit GST-inclusive rate; fall back to derive from totalAmount.
                    // server rateWithGST is the gross (pre-discount) rate; refund is on the net rate
                    Rate           = it.RateWithGST > 0 ? POS.Client.Services.PurchaseRateMath.NetRateWithGst(it.RateWithoutGST, it.DiscountPercent, it.GstPercent)
                                     : (it.Qty > 0 ? Math.Round(it.TotalAmount / it.Qty, 2) : 0),
                    RateWithoutGst = it.RateWithoutGST,
                    GstPercent     = it.GstPercent,
                    Mrp            = it.Mrp,
                    DiscountPercent = it.DiscountPercent,
                    ReasonCode     = "other",
                };
                row.Changed += RecalculateTotals;
                ReturnItems.Add(row);
            }
            _isLoading = false;

            if (ReturnItems.Count == 0)
            {
                SetError("All items in this purchase have already been returned.");
                IsPurchaseLoaded = false;
                return;
            }

            RecalculateTotals();
            SetStatus($"Loaded purchase {OriginalBillNo}. Enter return quantities.");
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { if (IsBusy) SetBusy(false, string.Empty); }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // SELECT / CLEAR ALL
    // ═══════════════════════════════════════════════════════════════════════════
    [RelayCommand]
    public void SelectAll()
    {
        if (IsEditMode) return;
        foreach (var item in ReturnItems) item.ReturnQty = item.RemainingQty;
        RecalculateTotals();
    }

    [RelayCommand]
    public void ClearAll()
    {
        if (IsEditMode) return;
        foreach (var item in ReturnItems) item.ReturnQty = 0;
        RecalculateTotals();
    }

    [RelayCommand]
    public void RemoveItem(PurchaseReturnItem? item)
    {
        if (item == null || IsEditMode) return;
        ReturnItems.Remove(item);
        int n = 1;
        foreach (var r in ReturnItems) r.No = n++;
        RecalculateTotals();
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // TOTALS
    // ═══════════════════════════════════════════════════════════════════════════
    private void RecalculateTotals()
    {
        if (_isLoading || IsEditMode) return;

        decimal qty = 0, withtax = 0, taxable = 0, gst = 0;
        foreach (var i in ReturnItems)
        {
            if (i.ReturnQty <= 0) continue;
            decimal lineTotal   = Math.Round(i.Rate * i.ReturnQty, 2);
            decimal lineTaxable = i.GstPercent > 0
                ? Math.Round(lineTotal / (1m + i.GstPercent / 100m), 2)
                : lineTotal;
            qty     += i.ReturnQty;
            withtax += lineTotal;
            taxable += lineTaxable;
            gst     += lineTotal - lineTaxable;
        }

        // Backend persists GST as CGST + SGST (each = gst/2); returns have no IGST split.
        Sgst = Math.Round(gst / 2m, 2);
        Cgst = Math.Round(gst / 2m, 2);

        decimal rounded = Math.Round(withtax);
        TotalReturnQty = qty;
        WithtaxAmount  = Math.Round(withtax, 2);
        TaxableAmount  = Math.Round(taxable, 2);
        RoundOff       = Math.Round(rounded - withtax, 2);
        GrandTotal     = rounded;

        // Auto-track grand total until the operator overrides the settlement amount.
        if (!_settlementAmountTouched)
        {
            _suppressSettlementTouch = true;
            SettlementAmount = GrandTotal;
            _suppressSettlementTouch = false;
        }
    }

    private bool _suppressSettlementTouch;

    partial void OnSettlementAmountChanged(decimal value)
    {
        if (!_isLoading && !_suppressSettlementTouch) _settlementAmountTouched = true;
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // SAVE
    // ═══════════════════════════════════════════════════════════════════════════
    [RelayCommand]
    public async Task SaveAsync() => await SaveCoreAsync(triggerPrint: false);

    [RelayCommand]
    public async Task SaveAndPrintAsync() => await SaveCoreAsync(triggerPrint: true);

    private Task SaveCoreAsync(bool triggerPrint)
        => RunExclusiveAsync(() => PostReturnAsync(triggerPrint));

    private async Task PostReturnAsync(bool triggerPrint)
    {
        if (IsEditMode)
        {
            await SaveEditAsync(triggerPrint);
            return;
        }

        if (!IsPurchaseLoaded || string.IsNullOrEmpty(OriginalPurchaseId))
        {
            MessageBox.Show("Search and load an original purchase first.", "Validation",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var rows = ReturnItems.Where(i => i.ReturnQty > 0).ToList();
        if (rows.Count == 0)
        {
            MessageBox.Show("Enter return quantity for at least one item.", "Validation",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var confirm = MessageBox.Show(
            $"Create purchase return of {rows.Count} item(s) for Rs. {GrandTotal:N2}?\n" +
            $"Supplier: {SupplierName}\nSettlement: {SettlementType} — Rs. {SettlementAmount:N2}",
            "Confirm Purchase Return", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes) return;

        SetBusy(true, "Saving purchase return…");
        try
        {
            var request = new CreatePurchaseReturnRequest
            {
                OriginalPurchaseId = OriginalPurchaseId,
                ReferenceNumber    = string.IsNullOrWhiteSpace(ReferenceNumber) ? null : ReferenceNumber.Trim(),
                ReturnDate         = ReturnDate.ToString("yyyy-MM-ddTHH:mm:ss"),
                ReturnType         = ReturnType,
                ReturnCategory     = string.IsNullOrWhiteSpace(ReturnCategory) ? null : ReturnCategory,
                Reason             = string.IsNullOrWhiteSpace(Reason) ? null : Reason.Trim(),
                Notes              = string.IsNullOrWhiteSpace(Notes) ? null : Notes.Trim(),
                ReasonCode         = string.IsNullOrWhiteSpace(HeaderReasonCode) ? null : HeaderReasonCode,
                Status             = "completed",
                Items = rows.Select(i => new PurchaseReturnItemRequest
                {
                    ProductId      = i.ProductId,
                    Qty            = i.ReturnQty,
                    ReasonCode     = string.IsNullOrWhiteSpace(i.ReasonCode) ? null : i.ReasonCode,
                    ItemNotes      = string.IsNullOrWhiteSpace(i.ItemNotes) ? null : i.ItemNotes,
                    ReplacementQty = i.ReplacementQty,
                }).ToList(),
                Settlement = new PurchaseReturnSettlementRequest
                {
                    Type   = SettlementType,
                    Amount = SettlementAmount,
                },
            };

            var result = await _service.CreateAsync(request);
            if (result.Success)
            {
                var savedRef = result.Data?.ReferenceNumber ?? "Saved";
                PurchaseReturnPrintData? printData = triggerPrint ? BuildPrintData(savedRef) : null;
                if (printData != null) printData.DocumentId = result.Data?.Id ?? string.Empty;

                SetStatus($"Purchase return {savedRef} created.");
                ResetForm();
                await LoadTodayReturnsAsync();

                if (printData != null) PrintRequested?.Invoke(printData, true);
            }
            else { SetError(result.Message ?? "Purchase return failed."); }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    private async Task SaveEditAsync(bool triggerPrint)
    {
        SetBusy(true, "Updating purchase return…");
        try
        {
            var request = new UpdatePurchaseReturnRequest
            {
                ReferenceNumber = string.IsNullOrWhiteSpace(ReferenceNumber) ? null : ReferenceNumber.Trim(),
                ReturnDate      = ReturnDate.ToString("yyyy-MM-ddTHH:mm:ss"),
                ReturnType      = ReturnType,
                ReturnCategory  = string.IsNullOrWhiteSpace(ReturnCategory) ? null : ReturnCategory,
                Reason          = Reason ?? string.Empty,
                Notes           = Notes ?? string.Empty,
                ReasonCode      = string.IsNullOrWhiteSpace(HeaderReasonCode) ? null : HeaderReasonCode,
                Settlement      = new PurchaseReturnSettlementRequest { Type = SettlementType, Amount = SettlementAmount },
            };

            var result = await _service.UpdateAsync(EditingReturnId, request);
            if (result.Success)
            {
                var savedRef = ReferenceNumber;
                PurchaseReturnPrintData? printData = triggerPrint ? BuildPrintData(savedRef) : null;
                if (printData != null) printData.DocumentId = EditingReturnId;

                SetStatus($"Purchase return {savedRef} updated.");
                ResetForm();
                await LoadTodayReturnsAsync();

                if (printData != null) PrintRequested?.Invoke(printData, true);
            }
            else { SetError(result.Message ?? "Update failed."); }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    private PurchaseReturnPrintData BuildPrintData(string returnNo) => new()
    {
        FirmName       = "Perfect Wholesaler",
        ReturnNo       = returnNo,
        ReturnDate     = ReturnDate,
        OriginalBillNo = OriginalBillNo,
        ReturnCategory = ReturnCategory,
        ReasonCode     = HeaderReasonCode,
        Reason         = Reason,
        SupplierName   = SupplierName,
        SupplierMobile = SupplierMobile,
        SupplierGstin  = SupplierGstin,
        SupplierAddress = SupplierAddress,
        SettlementType = SettlementType,
        TaxableAmount  = TaxableAmount,
        Sgst           = Sgst,
        Cgst           = Cgst,
        RoundOff       = RoundOff,
        GrandTotal     = GrandTotal,
        TotalQty       = TotalReturnQty,
        Items = ReturnItems.Where(i => i.ReturnQty > 0).Select((i, idx) => new PurchaseReturnPrintRow
        {
            No          = idx + 1,
            ProductName = i.ProductName,
            Qty         = i.ReturnQty,
            Mrp         = i.Mrp,
            Rate        = i.Rate,
            Amount      = i.ReturnAmount,
            Unit        = i.Unit,
            GstPercent  = i.GstPercent,
            Taxable     = TaxableOf(i.ReturnAmount, i.GstPercent),
            Gst         = i.ReturnAmount - TaxableOf(i.ReturnAmount, i.GstPercent),
        }).ToList(),
    };

    // ═══════════════════════════════════════════════════════════════════════════
    // RESET
    // ═══════════════════════════════════════════════════════════════════════════
    [RelayCommand]
    public void Reset() => ResetForm();

    private void ResetForm()
    {
        ReturnItems.Clear();
        SearchResults.Clear();
        IsSearchDropdownOpen = false;
        SearchQuery          = string.Empty;

        IsPurchaseLoaded   = false;
        OriginalPurchaseId = string.Empty;
        OriginalBillNo     = string.Empty;
        OriginalBillDate   = string.Empty;
        SupplierName       = string.Empty;
        SupplierMobile     = string.Empty;
        SupplierGstin      = string.Empty;
        SupplierAddress    = string.Empty;
        OriginalTotal      = 0;

        ReturnDate       = POS.Client.Helpers.IstDateTime.Instant;
        ReturnType       = "invoice";
        ReturnCategory   = "partial_return";
        HeaderReasonCode = "other";
        Reason           = string.Empty;
        Notes            = string.Empty;
        ReferenceNumber  = string.Empty;
        SettlementType   = "debit_note";

        _settlementAmountTouched = false;
        SettlementAmount = 0;

        IsEditMode      = false;
        EditingReturnId = string.Empty;
        EditingStatus   = string.Empty;

        TotalReturnQty = 0;
        WithtaxAmount  = 0;
        TaxableAmount  = 0;
        Sgst           = 0;
        Cgst           = 0;
        RoundOff       = 0;
        GrandTotal     = 0;

        ClearError();
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // RIGHT PANEL — Today's Purchase Returns
    // ═══════════════════════════════════════════════════════════════════════════
    partial void OnIsPastReturnsPanelVisibleChanged(bool value)
    {
        if (value) _ = LoadTodayReturnsAsync();
    }

    partial void OnFilterRefChanged(string value)    => ApplyTodayFilter();
    partial void OnFilterAmountChanged(string value) => ApplyTodayFilter();
    partial void OnFilterTextChanged(string value)   => ApplyTodayFilter();

    [RelayCommand]
    public void TogglePastReturnsPanel() => IsPastReturnsPanelVisible = !IsPastReturnsPanelVisible;

    [RelayCommand]
    public async Task RefreshTodayReturnsAsync() => await LoadTodayReturnsAsync();

    [RelayCommand]
    public void ClearTodayFilter()
    {
        FilterRef    = string.Empty;
        FilterAmount = string.Empty;
        FilterText   = string.Empty;
        ApplyTodayFilter();
    }

    private async Task LoadTodayReturnsAsync()
    {
        IsTodayReturnsLoading = true;
        try
        {
            var today  = POS.Client.Helpers.IstDateTime.Today;
            var result = await _service.GetAllAsync(today, today, page: 1, pageSize: 200);
            _allTodayReturns.Clear();
            _allTodayReturns.AddRange(result.Items.OrderByDescending(r => r.ReturnDate));
            TodayReturnCount = _allTodayReturns.Count;
            TodayGrandTotal  = _allTodayReturns.Where(r => !string.Equals(r.Status, "cancelled", StringComparison.OrdinalIgnoreCase))
                                               .Sum(r => r.GrandTotal);
            ApplyTodayFilter();
        }
        catch { /* non-critical */ }
        finally { IsTodayReturnsLoading = false; }
    }

    private void ApplyTodayFilter()
    {
        const StringComparison ci = StringComparison.OrdinalIgnoreCase;
        IEnumerable<PurchaseReturnListItem> q = _allTodayReturns;

        if (!string.IsNullOrWhiteSpace(FilterRef))
            q = q.Where(r => r.ReferenceNumber.Contains(FilterRef.Trim(), ci));
        if (!string.IsNullOrWhiteSpace(FilterAmount))
        {
            var amt = FilterAmount.Trim();
            q = q.Where(r => r.GrandTotal.ToString("0.##").Contains(amt) || r.GrandTotal.ToString("0").Contains(amt));
        }
        if (!string.IsNullOrWhiteSpace(FilterText))
        {
            var t = FilterText.Trim();
            q = q.Where(r => r.SupplierName.Contains(t, ci) || r.ReturnDate.ToString("dd/MM/yy").Contains(t, ci));
        }

        TodayReturns.Clear();
        foreach (var r in q) TodayReturns.Add(r);
    }

    /// <summary>Raised when a saved (non-draft) return must open in the read-only viewer.</summary>
    public event Action<BillDetailDocument>? ViewBillRequested;

    // ── View a saved return (read-only window); a draft loads into the form (edit mode) ──
    [RelayCommand]
    public async Task ViewReturnAsync(PurchaseReturnListItem? row)
    {
        if (row == null || string.IsNullOrEmpty(row.Id)) return;

        SetBusy(true, "Loading return…");
        try
        {
            var detail = await _service.GetByIdAsync(row.Id);
            if (detail == null) { SetError("Return not found."); return; }

            if (!BillLifecycle.IsHold(detail.Status))
            {
                ViewBillRequested?.Invoke(PurchaseReturnBillDetailMapper.From(detail));
                return;
            }

            ResetForm();

            IsEditMode      = true;
            EditingReturnId = detail.Id;
            EditingStatus   = detail.Status;
            IsPurchaseLoaded = true;

            OriginalPurchaseId = detail.OriginalPurchase?.Id ?? string.Empty;
            OriginalBillNo     = detail.OriginalPurchase?.ReferenceNumber ?? string.Empty;
            OriginalBillDate   = detail.OriginalPurchase != null
                ? detail.OriginalPurchase.BillDate.ToString("dd/MM/yyyy") : string.Empty;
            SupplierName    = detail.Supplier?.Name   ?? string.Empty;
            SupplierMobile  = detail.Supplier?.Mobile ?? string.Empty;
            SupplierGstin   = detail.Supplier?.Gstin  ?? string.Empty;

            ReferenceNumber = detail.ReferenceNumber;
            ReturnDate      = detail.ReturnDate;
            ReturnType      = string.IsNullOrEmpty(detail.ReturnType) ? "invoice" : detail.ReturnType;
            ReturnCategory  = string.IsNullOrEmpty(detail.ReturnCategory) ? "partial_return" : detail.ReturnCategory;
            HeaderReasonCode = string.IsNullOrEmpty(detail.ReasonCode) ? "other" : detail.ReasonCode;
            Reason          = detail.Reason;
            Notes           = detail.Notes;
            SettlementType  = string.IsNullOrEmpty(detail.Settlement.Type) ? "debit_note" : detail.Settlement.Type;

            _isLoading = true;
            int no = 1;
            foreach (var it in detail.Items)
            {
                var row2 = new PurchaseReturnItem
                {
                    No             = no++,
                    ProductId      = it.Product?.Id   ?? string.Empty,
                    ProductName    = it.Product?.Name ?? string.Empty,
                    Unit           = it.Product?.Unit ?? string.Empty,
                    PurchasedQty   = it.Qty,
                    RemainingQty   = it.Qty,
                    Rate           = it.RateWithGST,
                    RateWithoutGst = it.RateWithoutGST,
                    GstPercent     = it.GstPercent,
                    Mrp            = it.Mrp,
                    DiscountPercent = it.DiscountPercent,
                    IsLocked       = true,
                    ReasonCode     = string.IsNullOrEmpty(it.ReasonCode) ? "other" : it.ReasonCode,
                    ItemNotes      = it.ItemNotes,
                    ReplacementQty = it.ReplacementQty,
                    ReturnQty      = it.Qty,
                    ReturnAmount   = it.TotalAmount,
                };
                ReturnItems.Add(row2);
            }
            _isLoading = false;

            // Totals come straight from the saved summary (authoritative).
            OriginalTotal  = detail.Summary.FinalAmount;
            TotalReturnQty = detail.TotalQty;
            WithtaxAmount  = detail.Summary.FinalAmount;
            TaxableAmount  = detail.Summary.TaxableAmount;
            Sgst           = Math.Round(detail.Summary.GstAmount / 2m, 2);
            Cgst           = Math.Round(detail.Summary.GstAmount / 2m, 2);
            RoundOff       = detail.Summary.RoundOff;
            GrandTotal     = detail.Summary.FinalAmount;
            _settlementAmountTouched = true;
            SettlementAmount = detail.Settlement.Amount;

            SetStatus($"Editing return {ReferenceNumber} ({EditingStatus}). Item lines are locked; metadata is editable.");
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { if (IsBusy) SetBusy(false, string.Empty); }
    }

    [RelayCommand]
    public async Task ReprintReturnAsync(PurchaseReturnListItem? row)
    {
        if (row == null || string.IsNullOrEmpty(row.Id)) return;
        SetBusy(true, "Loading return for print…");
        try
        {
            var detail = await _service.GetByIdAsync(row.Id);
            if (detail == null) { SetError("Return not found."); return; }
            PrintRequested?.Invoke(BuildPrintDataFromDetail(detail), false);
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    private static decimal TaxableOf(decimal inclusive, decimal gstPercent) =>
        gstPercent > 0 ? Math.Round(inclusive / (1m + gstPercent / 100m), 2) : inclusive;

    private static PurchaseReturnPrintData BuildPrintDataFromDetail(PurchaseReturnDetail d) => new()
    {
        DocumentId     = d.Id,
        BillDiscount   = d.Summary.OverallDiscountAmount,
        FirmName       = "Perfect Wholesaler",
        ReturnNo       = d.ReferenceNumber,
        ReturnDate     = d.ReturnDate,
        OriginalBillNo = d.OriginalPurchase?.ReferenceNumber ?? string.Empty,
        ReturnCategory = d.ReturnCategory,
        ReasonCode     = d.ReasonCode,
        Reason         = d.Reason,
        SupplierName   = d.Supplier?.Name   ?? string.Empty,
        SupplierMobile = d.Supplier?.Mobile ?? string.Empty,
        SupplierGstin  = d.Supplier?.Gstin  ?? string.Empty,
        SettlementType = d.Settlement.Type,
        TaxableAmount  = d.Summary.TaxableAmount,
        Sgst           = Math.Round(d.Summary.GstAmount / 2m, 2),
        Cgst           = Math.Round(d.Summary.GstAmount / 2m, 2),
        RoundOff       = d.Summary.RoundOff,
        GrandTotal     = d.Summary.FinalAmount,
        TotalQty       = d.TotalQty,
        Items = d.Items.Select((it, idx) => new PurchaseReturnPrintRow
        {
            No          = idx + 1,
            ProductName = it.Product?.Name ?? string.Empty,
            Qty         = it.Qty,
            Mrp         = it.Mrp,
            Rate        = it.RateWithGST,
            Amount      = it.TotalAmount,
            Unit        = it.Product?.Unit ?? string.Empty,
            GstPercent  = it.GstPercent,
            Taxable     = it.TaxableAmount > 0 ? it.TaxableAmount : null,
            Gst         = it.GstAmount,
        }).ToList(),
    };

    [RelayCommand]
    public async Task CancelReturnAsync(PurchaseReturnListItem? row)
    {
        if (row == null || string.IsNullOrEmpty(row.Id)) return;
        if (string.Equals(row.Status, "cancelled", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show("This return is already cancelled.", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var confirm = MessageBox.Show(
            $"Cancel purchase return {row.ReferenceNumber}?\nSupplier-side stock will be restored. This cannot be undone.",
            "Confirm Cancel", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes) return;

        SetBusy(true, "Cancelling return…");
        try
        {
            var result = await _service.CancelAsync(row.Id);
            if (result.Success)
            {
                SetStatus($"Return {row.ReferenceNumber} cancelled.");
                if (IsEditMode && EditingReturnId == row.Id) ResetForm();
                await LoadTodayReturnsAsync();
            }
            else { SetError(result.Message ?? "Cancel failed."); }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // Keyboard helpers (selected row edit)
    // ═══════════════════════════════════════════════════════════════════════════
    [RelayCommand]
    public void RemoveSelectedItem()
    {
        if (SelectedItem != null) RemoveItem(SelectedItem);
    }

    private void SetStatus(string msg) => StatusMessage = msg;

    // ── Export (Excel / PDF) ───────────────────────────────────────────
    public bool CanExport => _permissions.CanExport(AppModules.Purchases);

    public string ExportTitle => "Purchase Returns";

    public IReadOnlyList<ExportColumn> ExportColumns { get; } = ExportColumnBuilder.For<PurchaseReturnListItem>()
        .Text("Return #", r => r.ReferenceNumber)
        .Text("Original Bill #", r => r.OriginalPurchase?.ReferenceNumber ?? string.Empty)
        .Date("Date", r => r.ReturnDate)
        .Text("Supplier", r => r.SupplierName)
        .Currency("Total", r => r.GrandTotal, ExportTotal.Sum)
        .Text("Status", r => r.Status)
        .Build();

    public IReadOnlyList<(string, string)> ExportFilterSummary() =>
        new[] { ("Date", POS.Client.Helpers.IstDateTime.Today.ToString("dd-MM-yyyy")) };

    public async Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        var result = await _service.GetAllAsync(POS.Client.Helpers.IstDateTime.Today, POS.Client.Helpers.IstDateTime.Today, page: page, pageSize: pageSize);
        return new ExportPage(result.Items.Cast<object>().ToList(), result.TotalCount);
    }

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
