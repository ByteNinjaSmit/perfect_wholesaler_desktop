using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;

namespace POS.Client.ViewModels;

/// <summary>
/// Sale Refund without a bill: the operator scans / searches products, keys quantity and price, picks the
/// reason and where the goods go, then pays the customer out of Cash &amp; Bank. Same billing-screen layout
/// and shortcuts as Sale Invoice / Sale Return.
/// </summary>
public partial class SaleRefundViewModel : BaseViewModel, IExportableList
{
    private const string ScreenTitle = "Sale Refund";
    private const int SearchDebounceMs = 90;
    private const int MinLiveSearchChars = 2;
    private const int TodayPageSize = 100;
    private const decimal MoneyEpsilon = 0.01m;

    private readonly ISaleRefundService _refunds;
    private readonly IProductService _products;
    private readonly IStockLocationProvider _locations;
    private readonly ICashBankService _cashBank;
    private readonly ICashSessionService _cashSessions;
    private readonly IAuthService _auth;
    private readonly IPermissionService _permissions;
    private readonly ITabularExportService _exporter;
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(1) };
    private CancellationTokenSource? _searchCts;
    private bool _syncingDefaults;

    // ── Scope ──
    public ObservableCollection<StockLocation> ScopeOptions { get; } = new();
    [ObservableProperty] private StockLocation? _selectedScope;
    [ObservableProperty] private bool _isSuperAdmin;
    public bool IsStoreScoped => !IsSuperAdmin;
    [ObservableProperty] private string _scopeStoreName = string.Empty;
    public string ScopeDisplayName => SelectedScope?.Name ?? ScopeStoreName;

    // ── Header ──
    [ObservableProperty] private string _currentDateTime = string.Empty;
    [ObservableProperty] private DateTime _refundDate = IstDateTime.Instant;
    [ObservableProperty] private bool _isTodayPanelVisible = true;

    // ── Item search ──
    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private bool _isSearchDropdownOpen;
    public ObservableCollection<Product> SearchResults { get; } = new();

    // ── Defaults applied to every line (each line can still differ) ──
    public IReadOnlyList<BusinessOpsEnums.Option> ReasonOptions => SaleRefundEnums.ReasonOptions;
    public IReadOnlyList<BusinessOpsEnums.Option> DispositionOptions => SaleRefundEnums.DispositionOptions;
    [ObservableProperty] private string _reasonCode = SaleRefundEnums.ReasonOther;
    [ObservableProperty] private string _disposition = SaleRefundEnums.DispositionRestock;

    // ── Customer (optional) ──
    [ObservableProperty] private string _customerName = string.Empty;
    [ObservableProperty] private string _customerMobile = string.Empty;
    [ObservableProperty] private string _notes = string.Empty;

    // ── Lines ──
    public ObservableCollection<SaleRefundLine> Lines { get; } = new();
    [ObservableProperty] private SaleRefundLine? _selectedLine;
    public decimal TotalQty => Lines.Sum(l => l.Qty);
    public decimal RefundTotal => decimal.Round(Lines.Sum(l => l.Amount), 2);
    public int ItemCount => Lines.Count;
    public bool HasLines => Lines.Count > 0;
    public bool HasGoodsOutOfStock => Lines.Any(l => l.Disposition != SaleRefundEnums.DispositionRestock);

    // ── Today's refunds panel ──
    public ObservableCollection<SaleRefundRecord> TodayRefunds { get; } = new();
    [ObservableProperty] private bool _isTodayLoading;
    [ObservableProperty] private int _todayCount;
    [ObservableProperty] private decimal _todayTotal;
    [ObservableProperty] private string _filterText = string.Empty;
    private List<SaleRefundRecord> _todayAll = new();

    public bool CanCreate => _permissions.CanCreate(AppModules.Returns);

    // ── View hooks (dialogs / windows live in the view) ──
    /// <summary>Show the Cash &amp; Bank payout window; true when the refund was paid and recorded.</summary>
    public event Func<SaleSettlementViewModel, bool>? PayoutRequested;
    public event Action<SaleReturnPrintData, bool>? PrintRequested;
    /// <summary>Cash-session gate failed on entry: warn and leave the screen.</summary>
    public event Action<string>? CashSessionGateBlocked;
    public event Action? FocusSearchRequested;

    public SaleRefundViewModel(
        ISaleRefundService refunds, IProductService products, IStockLocationProvider locations,
        ICashBankService cashBank, ICashSessionService cashSessions,
        IAuthService auth, IPermissionService permissions, ITabularExportService exporter)
    {
        _refunds = refunds;
        _products = products;
        _locations = locations;
        _cashBank = cashBank;
        _cashSessions = cashSessions;
        _auth = auth;
        _permissions = permissions;
        _exporter = exporter;

        Lines.CollectionChanged += OnLinesChanged;
        _clock.Tick += (_, _) =>
        {
            CurrentDateTime = IstDateTime.Now.ToString("dd-MMM-yyyy  hh:mm:ss tt");
            RefundDate = IstDateTime.Instant;
        };
        CurrentDateTime = IstDateTime.Now.ToString("dd-MMM-yyyy  hh:mm:ss tt");
    }

    /// <summary>The 1-second clock only runs while the screen is on display.</summary>
    public void StartClock() => _clock.Start();
    public void StopClock() => _clock.Stop();

    // ═══════════════════════════════════════════════════════════════════════
    // INIT
    // ═══════════════════════════════════════════════════════════════════════
    [RelayCommand]
    public async Task InitAsync()
    {
        var user = _auth.CurrentUser;
        IsSuperAdmin = user != null && string.IsNullOrEmpty(user.StoreId);
        OnPropertyChanged(nameof(IsStoreScoped));
        ScopeStoreName = string.IsNullOrWhiteSpace(user?.StoreName) ? "My Store" : user!.StoreName!;

        try
        {
            var list = await _locations.GetForCurrentUserAsync();
            ScopeOptions.Clear();
            foreach (var l in list) ScopeOptions.Add(l);
            SelectedScope = ScopeOptions.FirstOrDefault(l => !l.IsWarehouse && l.Id == user?.StoreId) ?? ScopeOptions.FirstOrDefault();
        }
        catch (Exception ex) { SetError(ex.Message); return; }

        ResetForm();
        await LoadTodayAsync();

        // A store counter needs today's cash session before any money moves.
        if (!IsSuperAdmin)
        {
            var gate = await EvaluateCashSessionAsync();
            if (!gate.Allowed) CashSessionGateBlocked?.Invoke(gate.Message);
        }
    }

    partial void OnSelectedScopeChanged(StockLocation? value)
    {
        OnPropertyChanged(nameof(ScopeDisplayName));
        _ = LoadTodayAsync();
    }

    // ═══════════════════════════════════════════════════════════════════════
    // ITEM SEARCH
    // ═══════════════════════════════════════════════════════════════════════
    partial void OnSearchTextChanged(string value)
    {
        _searchCts?.Cancel();
        if (value.Trim().Length < MinLiveSearchChars) { SearchResults.Clear(); IsSearchDropdownOpen = false; return; }
        _searchCts = new CancellationTokenSource();
        _ = LiveSearchAsync(value.Trim(), _searchCts.Token);
    }

    private async Task LiveSearchAsync(string query, CancellationToken ct)
    {
        try
        {
            await Task.Delay(SearchDebounceMs, ct);
            var results = await _products.SearchAsync(query);
            if (ct.IsCancellationRequested) return;
            ShowResults(results);
        }
        catch (OperationCanceledException) { }
        catch { /* the Enter / button path reports search errors */ }
    }

    private void ShowResults(IEnumerable<Product> results)
    {
        SearchResults.Clear();
        foreach (var p in results) SearchResults.Add(p);
        IsSearchDropdownOpen = SearchResults.Count > 0;
    }

    /// <summary>
    /// Enter / scan: an exact barcode (or a single match) is added on the first Enter; several matches open
    /// the dropdown, and Enter on an open dropdown takes the exact hit if listed, else the top row.
    /// </summary>
    [RelayCommand]
    public async Task ScanAsync()
    {
        var query = SearchText?.Trim();
        if (string.IsNullOrEmpty(query)) return;

        _searchCts?.Cancel();
        var cts = new CancellationTokenSource();
        _searchCts = cts;
        try
        {
            var wasOpen = IsSearchDropdownOpen && SearchResults.Count > 0;
            var pick = ProductScanResolver.FindExact(SearchResults, query, p => p.Barcode);

            if (pick == null)
            {
                Product? exact = null;
                try { exact = await _products.GetByBarcodeAsync(query); }
                catch (System.Net.Http.HttpRequestException) { /* not a barcode: fall back to name search */ }
                if (cts.IsCancellationRequested) return;
                pick = exact;
            }

            if (pick == null)
            {
                var found = wasOpen ? SearchResults.ToList() : await _products.SearchAsync(query);
                if (cts.IsCancellationRequested) return;
                pick = ProductScanResolver.PickExactOrSingle(found, query, p => p.Barcode);
                if (pick == null && found.Count > 1)
                {
                    if (!wasOpen) { ShowResults(found); return; }
                    pick = found[0];
                }
                if (pick == null) { SetError($"No product found for \"{query}\"."); return; }
            }

            AddProduct(pick);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { SetError(ex.Message); }
    }

    [RelayCommand]
    public void AddProduct(Product? product)
    {
        if (product == null) return;
        IsSearchDropdownOpen = false;
        SearchResults.Clear();
        SearchText = string.Empty;

        var existing = Lines.FirstOrDefault(l => l.ProductId == product.Id);
        if (existing != null) { existing.Qty += 1; SelectedLine = existing; return; }

        // A no-bill refund always prices at the sale (retail) rate, whatever the scope.
        var rate = product.RetailRate;
        var line = new SaleRefundLine
        {
            No = Lines.Count + 1,
            ProductId = product.Id,
            ProductName = product.Name,
            Barcode = product.Barcode,
            Unit = product.Unit,
            Qty = 1,
            Rate = rate,
            ReasonCode = ReasonCode,
        };
        line.Disposition = Disposition;   // after the reason: the header disposition wins for a new line
        Lines.Add(line);
        SelectedLine = line;
    }

    [RelayCommand]
    public void FocusSearch() => FocusSearchRequested?.Invoke();

    // ═══════════════════════════════════════════════════════════════════════
    // LINES + DEFAULTS
    // ═══════════════════════════════════════════════════════════════════════
    private void OnLinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems != null) foreach (SaleRefundLine l in e.NewItems) l.PropertyChanged += OnLinePropertyChanged;
        if (e.OldItems != null) foreach (SaleRefundLine l in e.OldItems) l.PropertyChanged -= OnLinePropertyChanged;
        RaiseTotals();
    }

    private void OnLinePropertyChanged(object? sender, PropertyChangedEventArgs e) => RaiseTotals();

    private void RaiseTotals()
    {
        OnPropertyChanged(nameof(TotalQty));
        OnPropertyChanged(nameof(RefundTotal));
        OnPropertyChanged(nameof(ItemCount));
        OnPropertyChanged(nameof(HasLines));
        OnPropertyChanged(nameof(HasGoodsOutOfStock));
    }

    // Header reason / disposition set every line at once; per-line combos refine afterwards.
    partial void OnReasonCodeChanged(string value)
    {
        if (_syncingDefaults) return;
        _syncingDefaults = true;
        Disposition = SaleRefundEnums.DefaultDisposition(value);
        _syncingDefaults = false;
        foreach (var l in Lines) l.ReasonCode = value;   // each line then resets its own disposition
        foreach (var l in Lines) l.Disposition = Disposition;
    }

    partial void OnDispositionChanged(string value)
    {
        if (_syncingDefaults) return;
        foreach (var l in Lines) l.Disposition = value;
    }

    [RelayCommand]
    public void RemoveLine(SaleRefundLine? line)
    {
        if (line == null) return;
        Lines.Remove(line);
        var n = 1;
        foreach (var l in Lines) l.No = n++;
    }

    [RelayCommand]
    public void RemoveSelectedLine() { if (SelectedLine != null) RemoveLine(SelectedLine); }

    [RelayCommand]
    public void ClearAll() { Lines.Clear(); SelectedLine = null; }

    [RelayCommand]
    public void Reset()
    {
        ResetForm();
        FocusSearchRequested?.Invoke();
    }

    private void ResetForm()
    {
        Lines.Clear();
        SelectedLine = null;
        SearchText = string.Empty;
        SearchResults.Clear();
        IsSearchDropdownOpen = false;
        CustomerName = CustomerMobile = Notes = string.Empty;
        _syncingDefaults = true;
        ReasonCode = SaleRefundEnums.ReasonOther;
        Disposition = SaleRefundEnums.DispositionRestock;
        _syncingDefaults = false;
        HasError = false;
    }

    // ═══════════════════════════════════════════════════════════════════════
    // SAVE
    // ═══════════════════════════════════════════════════════════════════════
    [RelayCommand] private Task SaveAsync() => RunExclusiveAsync(() => SaveCoreAsync(print: false));
    [RelayCommand] private Task SaveAndPrintAsync() => RunExclusiveAsync(() => SaveCoreAsync(print: true));

    private async Task SaveCoreAsync(bool print)
    {
        if (!CanCreate) { DialogService.Warning("You don't have permission.", "Access Denied"); return; }
        if (SelectedScope == null) { DialogService.Warning("Choose the store or warehouse this refund belongs to.", ScreenTitle); return; }
        if (Lines.Count == 0 || Lines.Any(l => l.Qty <= 0))
        {
            DialogService.Warning("Add at least one product, each with a quantity above 0.", ScreenTitle);
            return;
        }
        if (Lines.Any(l => l.Rate <= 0))
        {
            DialogService.Warning("Enter the refund price for every product.", ScreenTitle);
            return;
        }

        var gate = await EvaluateCashSessionAsync();
        if (!gate.Allowed) { DialogService.Warning(gate.Message, "Cash Session Required"); return; }

        var location = SelectedScope;
        var total = RefundTotal;
        var request = new CreateSaleRefundRequest
        {
            ScopeStoreId = location.StoreId,
            ScopeWarehouseId = location.WarehouseId,
            CustomerName = NullIfBlank(CustomerName),
            CustomerMobile = NullIfBlank(CustomerMobile),
            Notes = NullIfBlank(Notes),
            Items = Lines.Select(l => new SaleRefundLineRequest
            {
                ProductId = l.ProductId, Qty = l.Qty, Rate = l.Rate,
                ReasonCode = l.ReasonCode, Disposition = l.Disposition,
            }).ToList(),
        };

        SaleRefundRecord? created = null;
        var payout = BuildPayout(request, location, total, r => created = r);
        var settled = PayoutRequested?.Invoke(payout) ?? false;
        if (!settled || created == null) return;

        if (print) PrintRequested?.Invoke(BuildPrintData(created), true);
        else DialogService.Info($"Refund #{created.ReferenceNumber} of ₹{created.TotalAmount:N2} recorded.", ScreenTitle);

        ResetForm();
        await LoadTodayAsync();
        FocusSearchRequested?.Invoke();
    }

    /// <summary>The shared Cash &amp; Bank window, set up so the legs must add up to the whole refund.</summary>
    private SaleSettlementViewModel BuildPayout(
        CreateSaleRefundRequest request, StockLocation location, decimal total, Action<SaleRefundRecord> onCreated)
    {
        var detail = new SaleDetail
        {
            Id = string.Empty,
            BillNo = "Refund",
            StoreId = location.StoreId ?? string.Empty,
            Customer = new SaleCustomerNested { Name = request.CustomerName ?? string.Empty, Mobile = request.CustomerMobile ?? string.Empty },
            Summary = new SaleSummaryNested { GrandTotal = total, FinalAmount = total },
        };
        return new SaleSettlementViewModel(
            async req =>
            {
                var legs = req.Legs ?? new List<SettleLeg>();
                var paid = decimal.Round(legs.Sum(l => l.Amount), 2);
                if (Math.Abs(paid - total) > MoneyEpsilon)
                    return (false, $"Pay out the whole refund: ₹{total:N2} (entered ₹{paid:N2}).");

                request.Payments = legs.Select(l => new SaleRefundPaymentRequest
                {
                    Method = l.Method, AccountId = l.AccountId ?? string.Empty, Amount = l.Amount,
                }).ToList();
                var record = await _refunds.CreateAsync(request);
                if (record == null) return (false, "The refund could not be saved.");
                onCreated(record);
                return (true, string.Empty);
            },
            _cashBank, detail,
            accountStoreId: location.StoreId,
            accountFilter: location.IsWarehouse ? a => a.IsHeadOfficeAccount : null)
        {
            OutstandingCaption = "Refund to pay the customer",
            TotalCaption = "Refund total: ",
            PaidCaption = "Already refunded: ",
            ChooseAccountReason = SaleSettlementViewModel.ChoosePayingAccountReason,
        };
    }

    /// <summary>A refund moves cash, so a store needs a cash session opened today (same rule as Sale Return).</summary>
    private async Task<CashSessionGate.Result> EvaluateCashSessionAsync()
    {
        var allowed = new CashSessionGate.Result { Status = CashSessionGate.GateStatus.Allowed };
        var location = SelectedScope;
        if (location == null || location.IsWarehouse) return allowed;
        CashSession? active;
        try { active = await _cashSessions.GetActiveAsync(location.StoreId); }
        catch { return allowed; } // a network blip must not brick the screen; the server still validates the payout
        return CashSessionGate.Evaluate(active, location.Name, ScreenTitle);
    }

    private static string? NullIfBlank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    // ═══════════════════════════════════════════════════════════════════════
    // TODAY'S REFUNDS PANEL
    // ═══════════════════════════════════════════════════════════════════════
    private string? ScopedStoreFilter() =>
        IsSuperAdmin ? SelectedScope?.StoreId : _auth.CurrentUser?.StoreId;

    private static (string From, string To) TodayRangeIst()
    {
        var day = IstDateTime.Today.ToString("yyyy-MM-dd");
        return ($"{day}T00:00:00+05:30", $"{day}T23:59:59.999+05:30");
    }

    [RelayCommand]
    public async Task RefreshTodayAsync() => await LoadTodayAsync();

    private async Task LoadTodayAsync()
    {
        IsTodayLoading = true;
        try
        {
            var (from, to) = TodayRangeIst();
            var page = await _refunds.ListAsync(ScopedStoreFilter(), from, to, 1, TodayPageSize);
            _todayAll = page.Items.ToList();
            ApplyTodayFilter();
        }
        catch { /* the panel just stays as it was */ }
        finally { IsTodayLoading = false; }
    }

    partial void OnFilterTextChanged(string value) => ApplyTodayFilter();

    private void ApplyTodayFilter()
    {
        var q = FilterText?.Trim() ?? string.Empty;
        var rows = q.Length == 0
            ? _todayAll
            : _todayAll.Where(r =>
                r.ReferenceNumber.Contains(q, StringComparison.OrdinalIgnoreCase)
                || r.CustomerDisplay.Contains(q, StringComparison.OrdinalIgnoreCase)
                || r.ItemsSummary.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        TodayRefunds.Clear();
        foreach (var r in rows) TodayRefunds.Add(r);
        TodayCount = TodayRefunds.Count;
        TodayTotal = TodayRefunds.Sum(r => r.TotalAmount);
    }

    [RelayCommand] private void ClearTodayFilter() => FilterText = string.Empty;
    [RelayCommand] private void TogglePanel() => IsTodayPanelVisible = !IsTodayPanelVisible;

    [RelayCommand]
    private void ReprintRefund(SaleRefundRecord? record)
    {
        if (record != null) PrintRequested?.Invoke(BuildPrintData(record), false);
    }

    [RelayCommand]
    private void ViewRefund(SaleRefundRecord? record)
    {
        if (record == null) return;
        var lines = string.Join("\n", record.Items.Select(i =>
            $"  {i.ProductName}  ×{i.Qty:0.##}  @ ₹{i.Rate:N2} = ₹{i.Amount:N2}   [{SaleRefundEnums.ReasonLabel(i.ReasonCode)} → {SaleRefundEnums.DispositionLabel(i.Disposition)}]"));
        DialogService.Info(
            $"Refund #{record.ReferenceNumber}\n{record.DateDisplay} IST  ·  {record.LocationName}\nCustomer: {record.CustomerDisplay}\n\n{lines}\n\n" +
            $"Total: ₹{record.TotalAmount:N2}\nPaid via: {record.PaidVia}" +
            (string.IsNullOrWhiteSpace(record.Notes) ? string.Empty : $"\nNotes: {record.Notes}"),
            ScreenTitle);
    }

    /// <summary>Credit-note style print payload (reuses the Sale Return A4 / thermal templates).</summary>
    private static SaleReturnPrintData BuildPrintData(SaleRefundRecord r)
    {
        var rows = r.Items.Select((i, idx) => new SaleReturnPrintRow
        {
            No = idx + 1, ProductName = i.ProductName, Qty = i.Qty, Rate = i.Rate, Amount = i.Amount,
        }).ToList();
        return new SaleReturnPrintData
        {
            ReturnNo = r.ReferenceNumber,
            ReturnDate = r.RefundDate,
            OriginalBillNo = "No bill",
            ReturnMode = "Refund (no bill)",
            ReasonCode = string.Join(", ", r.Items.Select(i => SaleRefundEnums.ReasonLabel(i.ReasonCode)).Distinct()),
            Reason = r.Notes,
            StoreName = r.LocationName,
            Disposition = r.Items.FirstOrDefault()?.Disposition ?? string.Empty,
            CustomerName = r.Customer.Name,
            CustomerMobile = r.Customer.Mobile,
            SettlementType = "Refund",
            SettlementDirection = "refund_to_customer",
            SettlementBreakdown = r.Payments.Select(p => $"{BusinessOpsEnums.PaymentModeLabel(p.Method)} Rs. {p.Amount:N2}").ToList(),
            Items = rows,
            ReturnTotal = r.TotalAmount,
            SettlementAmount = r.TotalAmount,
            MoneyMoved = r.Payments.Where(p => !p.Method.Contains("credit", StringComparison.OrdinalIgnoreCase)).Sum(p => p.Amount),
            TotalQty = r.TotalQty,
        };
    }

    // ═══════════════════════════════════════════════════════════════════════
    // EXPORT (Excel / PDF): today's refunds, same scope as the panel
    // ═══════════════════════════════════════════════════════════════════════
    public bool CanExport => _permissions.CanExport(AppModules.Returns);
    public string ExportTitle => "Sale Refunds (No Bill)";

    public IReadOnlyList<ExportColumn> ExportColumns { get; } = ExportColumnBuilder.For<SaleRefundRecord>()
        .Text("Refund No", r => r.ReferenceNumber)
        .Text("Date", r => r.DateDisplay)
        .Text("Location", r => r.LocationName)
        .Text("Customer", r => r.CustomerDisplay)
        .Text("Items", r => r.ItemsSummary)
        .Text("Reason / Goods", r => r.ReasonSummary)
        .Currency("Amount", r => r.TotalAmount, ExportTotal.Sum)
        .Text("Paid Via", r => r.PaidVia)
        .Build();

    public IReadOnlyList<(string, string)> ExportFilterSummary() => new[]
    {
        ("Date", IstDateTime.Today.ToString("dd-MM-yyyy")),
        ("Store", ScopeDisplayName),
    };

    public async Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        var (from, to) = TodayRangeIst();
        var result = await _refunds.ListAsync(ScopedStoreFilter(), from, to, page, pageSize);
        return new ExportPage(result.Items.Cast<object>().ToList(), result.TotalCount);
    }

    [RelayCommand] private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);
    [RelayCommand] private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
