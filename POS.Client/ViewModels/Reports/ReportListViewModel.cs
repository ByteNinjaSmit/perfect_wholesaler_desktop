using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;

namespace POS.Client.ViewModels.Reports;

/// <summary>One selectable option for a filter combo (status / bill type / payment).</summary>
public sealed class FilterOption
{
    public string Label { get; init; } = string.Empty;
    /// <summary>Server value; empty string means "no constraint" (All).</summary>
    public string Value { get; init; } = string.Empty;
    public FilterOption(string label, string value) { Label = label; Value = value; }
}

/// <summary>A store choice for the scope combo. Empty <see cref="Id"/> = All stores.</summary>
public sealed class StoreOption
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public StoreOption(string id, string name) { Id = id; Name = name; }
}

/// <summary>One entry of the 5-way report scope selector.</summary>
public sealed class ScopeOption
{
    public string Label { get; init; } = string.Empty;
    /// <summary>Server value: warehouse | store | franchise | all_stores | company.</summary>
    public string Value { get; init; } = string.Empty;
    public ScopeOption(string label, string value) { Label = label; Value = value; }
}

/// <summary>
/// Reusable base for the transaction report screens (Sales / Purchase / Franchise).
/// Centralises the filter bar (date range, financial year, store scope, search,
/// status / bill-type / payment combos), pagination and RBAC-driven action
/// visibility, so each concrete report only supplies its fetch + row mapping.
///
/// Scope rules:
///   • super admin  → one scope picker (aggregate scopes on scope-aware reports, "All Stores" + every store); free choice.
///   • scoped user  → picker hidden (locked badge); every query forced to their own store.
/// Financial year:
///   • the selected FY id is sent as the X-Financial-Year-Id header and its date
///     range seeds the From/To range, so the report always stays within one FY.
/// </summary>
public abstract partial class ReportListViewModel : BaseViewModel, IExportableList
{
    private readonly IFinancialYearService _financialYearService;
    private readonly IStoreService _storeService;
    protected readonly IAuthService Auth;
    protected readonly IPermissionService Permissions;
    private readonly ITabularExportService _exporter;

    // ── Date range ─────────────────────────────────────────────
    [ObservableProperty] private DateTime _dateFrom = POS.Client.Helpers.IstDateTime.Today.AddMonths(-1);
    [ObservableProperty] private DateTime _dateTo = POS.Client.Helpers.IstDateTime.Today;

    // ── Single-day mode (Day Book) ─────────────────────────────
    /// <summary>
    /// Override to true on day-scoped reports (e.g. Day Book). Collapses the
    /// From/To range into one "Business Date" picker, keeps From == To, and
    /// defaults the range to today. Exposes Today / Yesterday quick actions.
    /// </summary>
    public virtual bool SingleDayMode => false;

    /// <summary>The From/To range shows only when the report is not single-day.</summary>
    public virtual bool ShowDateRange => !SingleDayMode;

    /// <summary>
    /// True when the report opens on today (clamped into the chosen financial year) instead of spanning the whole
    /// year - single-day reports and the Day Book (a From/To range that starts as today).
    /// </summary>
    protected virtual bool OpensOnToday => SingleDayMode;

    /// <summary>Period text for export headers / share requests: "dd-MM-yyyy to dd-MM-yyyy" (a range report may override).</summary>
    public virtual string PeriodText => SingleDayMode
        ? ExportFormatting.FormatDate(DateFrom)
        : $"{ExportFormatting.FormatDate(DateFrom)} to {ExportFormatting.FormatDate(DateTo)}";

    // Keep To pinned to From while in single-day mode (one calendar day).
    partial void OnDateFromChanged(DateTime value)
    {
        if (SingleDayMode && DateTo != value) DateTo = value;
        RefreshActiveDateChips();
    }

    partial void OnDateToChanged(DateTime value) => RefreshActiveDateChips();

    // ── Date preset chips (opt-in) ─────────────────────────────
    /// <summary>Override to true to show the quick date chips (Today, Last 7 Days, This Month, …) above the From/To pickers.</summary>
    public virtual bool ShowDatePresets => false;

    /// <summary>The quick date chips; a chip reads as active while the From/To range equals its range.</summary>
    public IReadOnlyList<DateRangeChip> DatePresetChips { get; } =
        ReportDatePresets.Options.Select(o => new DateRangeChip(o)).ToList();

    /// <summary>
    /// Override to true so Last 6 Months / Last Year roll back from today instead of using calendar months / the
    /// previous calendar year (Day Book). Must be a constant - it is not read during construction.
    /// </summary>
    protected virtual bool UsesRollingDatePresets => false;

    private DateRange? ResolveDatePreset(DateRangePreset preset, DateTime today) =>
        UsesRollingDatePresets ? ReportDatePresets.ResolveRolling(preset, today) : ReportDatePresets.Resolve(preset, today);

    [RelayCommand]
    private async Task SelectDatePresetAsync(DateRangeChip? chip)
    {
        if (chip == null) return;
        var range = ResolveDatePreset(chip.Preset, POS.Client.Helpers.IstDateTime.Today);
        if (range is not { } r) return;
        DateFrom = r.From;
        DateTo = r.To;
        Page = 1;
        await ReloadAsync();
    }

    private void RefreshActiveDateChips()
    {
        if (!ShowDatePresets) return;
        var today = POS.Client.Helpers.IstDateTime.Today;
        foreach (var chip in DatePresetChips)
        {
            var range = ResolveDatePreset(chip.Preset, today);
            chip.IsActive = range is { } r && r.From.Date == DateFrom.Date && r.To.Date == DateTo.Date;
        }
    }

    // ── Free-text search ───────────────────────────────────────
    [ObservableProperty] private string _searchText = string.Empty;

    // ── Financial year ─────────────────────────────────────────
    public ObservableCollection<FinancialYear> FinancialYears { get; } = new();
    [ObservableProperty] private FinancialYear? _selectedFinancialYear;
    /// <summary>Override to false on reports that don't filter by financial year (e.g. audit log, GST).</summary>
    public virtual bool ShowFinancialYearFilter => true;
    /// <summary>Override to false when the screen ignores the FY altogether: it is not loaded, so it never moves From/To.</summary>
    protected virtual bool UsesFinancialYear => true;

    // ── Store scope ────────────────────────────────────────────
    /// <summary>Store id → name, for resolving the store column on report rows.</summary>
    protected readonly Dictionary<string, string> StoreNames = new();
    public ObservableCollection<StoreOption> Stores { get; } = new();
    [ObservableProperty] private StoreOption? _selectedStore;
    [ObservableProperty] private string _lockedStoreName = string.Empty;

    // ── Report scope (internal source of truth for the query) ──
    /// <summary>Reports opt in to the company / warehouse / all-stores scopes by overriding this to true.</summary>
    public virtual bool SupportsScope => false;

    /// <summary>
    /// Scope values the query can carry. Not shown directly: the single scope picker
    /// below drives <see cref="SelectedScope"/>. Franchise is server-only (never offered).
    /// </summary>
    public ObservableCollection<ScopeOption> ScopeOptions { get; } = new()
    {
        new(ReportScopes.CompanyLabel, ReportScopes.Company),
        new(ReportScopes.WarehouseLabel, ReportScopes.Warehouse),
        new(ReportScopes.AllStoresLabel, ReportScopes.AllStores),
        new(ReportScopes.IndividualStoreLabel, ReportScopes.Store),
    };
    [ObservableProperty] private ScopeOption? _selectedScope;

    partial void OnSelectedScopeChanged(ScopeOption? value) => OnPropertyChanged(nameof(ShowStoreColumn));

    // ── Single scope picker (replaces the Scope + Store pair) ──
    /// <summary>Entire Company, Warehouse, All Stores, "— Stores —", then each store (super admin).</summary>
    public ObservableCollection<ScopePickerOption> ScopePickerOptions { get; } = new();
    [ObservableProperty] private ScopePickerOption? _selectedScopePick;

    /// <summary>The picker shows only for a super admin with more than one selectable option; otherwise the locked badge.</summary>
    public bool ShowScopePicker => UsesStoreFilter && Permissions.IsSuperAdmin && ScopePickerOptions.Count(o => o.IsSelectable) > 1;

    // Maps the picked option onto SelectedScope + SelectedStore. Picking a non-store
    // option always resets the store to "All Stores", so a store chosen earlier is
    // never sent with the warehouse / company / all-stores scope.
    partial void OnSelectedScopePickChanged(ScopePickerOption? oldValue, ScopePickerOption? newValue)
    {
        if (newValue == null) return;
        if (!newValue.IsSelectable)
        {
            SelectedScopePick = oldValue;
            return;
        }

        var scopeValue = ReportScopes.Normalize(newValue.ScopeValue);
        SelectedScope = ScopeOptions.FirstOrDefault(o => o.Value == scopeValue) ?? ScopeOptions.FirstOrDefault();
        SelectedStore = newValue.Kind == ScopePickerKind.Store
            ? Stores.FirstOrDefault(s => s.Id == newValue.StoreId) ?? Stores.FirstOrDefault()
            : Stores.FirstOrDefault(s => string.IsNullOrEmpty(s.Id));
    }

    private void RebuildScopePicker()
    {
        ScopePickerOptions.Clear();
        foreach (var option in ScopePickerOptionsBuilder.Build(Stores, SupportsScope))
            ScopePickerOptions.Add(option);
        SelectedScopePick = ScopePickerOptions.FirstOrDefault(o => o.IsSelectable);
        OnPropertyChanged(nameof(ShowScopePicker));

        // Super admin with a single choice (e.g. store list failed on a list report): show it as the badge.
        if (Permissions.IsSuperAdmin && !ShowScopePicker)
            LockedStoreName = SelectedScopePick?.Label ?? ReportScopes.AllStoresLabel;
    }

    // ── Category filter (inventory report) ─────────────────────
    public ObservableCollection<Category> Categories { get; } = new();
    [ObservableProperty] private Category? _selectedCategory;
    /// <summary>Override to true on reports that filter by product category (inventory).</summary>
    public virtual bool ShowCategoryFilter => false;

    // ── Stock status filter (inventory report) ─────────────────
    public ObservableCollection<FilterOption> StockStatusOptions { get; } = new()
    {
        new("All Stock", ""), new("In Stock", "in"),
        new("Low Stock", "low"), new("Out of Stock", "out"),
    };
    [ObservableProperty] private FilterOption? _selectedStockStatus;
    /// <summary>Override to true on reports with a current-stock availability band (inventory).</summary>
    public virtual bool ShowStockStatusFilter => false;

    // ── Status / type / payment combos ─────────────────────────
    public ObservableCollection<FilterOption> StatusOptions { get; } = new()
    {
        new("All Status", ""), new("Confirmed", "confirmed"),
        new("Draft (Held)", "draft"), new("Cancelled", "cancelled"),
    };
    [ObservableProperty] private FilterOption? _selectedStatus;

    public ObservableCollection<FilterOption> BillTypeOptions { get; } = new()
    {
        new("All Types", ""), new("Invoice", "invoice"), new("Estimate", "estimate"),
    };
    [ObservableProperty] private FilterOption? _selectedBillType;

    public ObservableCollection<FilterOption> PaymentOptions { get; } = new()
    {
        new("All Payments", ""), new("Cash", "cash"), new("Credit", "credit"), new("UPI / Online", "upi"),
    };
    [ObservableProperty] private FilterOption? _selectedPayment;

    public ObservableCollection<FilterOption> PaymentStatusOptions { get; } = new()
    {
        new("All", ""), new("Pending (Due)", "pending"),
        new("Paid", "paid"), new("Partial", "partial"), new("Unpaid", "unpaid"),
    };
    [ObservableProperty] private FilterOption? _selectedPaymentStatus;

    /// <summary>Override to false on reports that don't filter by bill type / payment (e.g. purchase).</summary>
    public virtual bool ShowTypeFilters => true;

    /// <summary>Caption of the bill-type combo (reports that re-use it for another dimension rename it).</summary>
    public virtual string BillTypeFilterLabel => "Bill Type";

    /// <summary>Caption of the payment combo (reports that re-use it for another dimension rename it).</summary>
    public virtual string PaymentFilterLabel => "Payment";

    /// <summary>Override to true on reports that carry a receivable (e.g. sales).</summary>
    public virtual bool ShowPaymentStatusFilter => false;

    /// <summary>
    /// Override to false on reports whose server list has no payment-method filter (the combo is hidden and the
    /// param is never sent). The bill-type combo is unaffected (see <see cref="ShowTypeFilters"/>).
    /// </summary>
    public virtual bool ShowPaymentMethodFilter => true;

    /// <summary>The payment combo shows when type filters are on and the report supports a payment-method filter.</summary>
    public bool ShowPaymentCombo => ShowTypeFilters && ShowPaymentMethodFilter;

    /// <summary>
    /// Override to false on head-office reports that are not store-scoped (warehouse sales): no store loading,
    /// no scope picker, <c>storeId</c> is never sent and the locked badge shows <see cref="FixedScopeLabel"/>.
    /// </summary>
    protected virtual bool UsesStoreFilter => true;

    /// <summary>Badge text of a report that does not use the store filter (e.g. the warehouse name).</summary>
    protected virtual string FixedScopeLabel => string.Empty;

    /// <summary>Caption above the locked scope badge.</summary>
    public virtual string ScopeBadgeCaption => "Store";

    /// <summary>Override to false on summary reports that have no status filter (e.g. profit).</summary>
    public virtual bool ShowStatusFilter => true;

    /// <summary>Override to false on reports with no free-text search (e.g. profit).</summary>
    public virtual bool ShowSearch => true;
    /// <summary>Caption of the search box.</summary>
    public virtual string SearchCaption => "Search";
    /// <summary>Longest search text the report's server accepts; 0 = no limit.</summary>
    public virtual int SearchMaxLength => 0;
    /// <summary>False where a screen places the Clear button beside its own filters.</summary>
    public virtual bool ShowClearButton => true;

    // ── Pagination ─────────────────────────────────────────────
    [ObservableProperty] private int _page = 1;
    [ObservableProperty] private int _pageSize = 50;
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private int _totalPages = 1;

    /// <summary>Rows-per-page choices for the shared pagination bar (every list/report screen).</summary>
    public ObservableCollection<int> PageSizeOptions { get; } = new() { 25, 50, 100, 200 };

    // Changing the page size restarts at page 1 — the old page number would
    // otherwise point at the wrong slice of a differently-sized result set.
    private bool _initializing = true;
    partial void OnPageSizeChanged(int value)
    {
        if (_initializing) return;
        Page = 1;
        _ = ReloadAsync();
    }

    public bool CanPrev => Page > 1;
    public bool CanNext => Page < TotalPages;
    public string PageInfo => TotalCount == 0
        ? "No records"
        : $"Page {Page} of {TotalPages}  ·  {TotalCount} record(s)";

    // ── Result summary (footer) ────────────────────────────────
    [ObservableProperty] private decimal _resultTotal;

    // Store column shows only when the result set can span multiple stores —
    // i.e. super admin viewing "All Stores". A scoped user or a specific-store
    // filter already pins every row to one store, so the column is redundant.
    public bool ShowStoreColumn => UsesStoreFilter && Permissions.IsSuperAdmin && string.IsNullOrEmpty(SelectedStore?.Id);

    partial void OnSelectedStoreChanged(StoreOption? value) => OnPropertyChanged(nameof(ShowStoreColumn));

    // ── RBAC action visibility ─────────────────────────────────
    public bool IsSuperAdmin => Permissions.IsSuperAdmin;
    protected abstract string ModuleKey { get; }
    public bool CanCancel => Permissions.CanDelete(ModuleKey) || Permissions.CanUpdate(ModuleKey);

    // ── Export ───────────────────────────────────────────────────
    /// <summary>Friendly module name for the export dialog title.</summary>
    public string ModuleLabel => ModuleCatalog.All.FirstOrDefault(m => m.Key == ModuleKey)?.Label ?? ModuleKey;

    /// <summary>
    /// "Choose fields..." (server-registry dialog) is offered only when the role has export
    /// permission AND the module has a live server-side export registry entry.
    /// </summary>
    public virtual bool CanChooseFields => Permissions.CanExport(ModuleKey) && ExportableModules.IsSupported(ModuleKey);

    /// <summary>
    /// Raised so the concrete report's View can open the export dialog (which owns
    /// IExportService + the SaveFileDialog) — mirrors the existing ShowXxxDialog
    /// event pattern used for payment-split / sale-return dialogs elsewhere.
    /// </summary>
    public event Func<string, string, Dictionary<string, string?>, string?, Task>? ExportRequested;

    [RelayCommand]
    private async Task ExportAsync()
    {
        if (!CanChooseFields || ExportRequested == null) return;
        var q = BuildQuery();
        var filters = new Dictionary<string, string?>
        {
            ["dateFrom"] = q.From?.ToString("yyyy-MM-dd"),
            ["dateTo"] = q.To?.ToString("yyyy-MM-dd"),
            ["search"] = q.Search,
            ["status"] = q.Status,
            ["billType"] = q.BillType,
            ["paymentMethod"] = q.PaymentMethod,
            ["paymentStatus"] = q.PaymentStatus,
            ["storeId"] = q.StoreId,
        };
        await ExportRequested.Invoke(ModuleKey, ModuleLabel, filters, q.FinancialYearId);
    }

    // ── Excel / PDF export (IExportableList) ──────────────────────
    private ReportQuery? _exportQuery;

    /// <summary>Button + commands are visible only for roles holding the export permission.</summary>
    public virtual bool CanExport => Permissions.CanExport(ModuleKey);

    public virtual string ExportTitle => ModuleLabel;

    /// <summary>Row columns of the export table; reports declare them once (static builder). Empty = sections only.</summary>
    public virtual IReadOnlyList<ExportColumn> ExportColumns => Array.Empty<ExportColumn>();

    /// <summary>Card-style blocks (valid after the first page was fetched).</summary>
    public virtual IReadOnlyList<ExportSection> ExportSections() => Array.Empty<ExportSection>();

    /// <summary>Fetch one page for an export. Reports map their service result to <see cref="ExportPage"/>.</summary>
    protected virtual Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct) =>
        throw new NotSupportedException($"{GetType().Name} does not support export.");

    /// <summary>Freezes the filter-bar state so later edits cannot change a running export.</summary>
    public virtual void BeginExport() => _exportQuery = BuildQuery();

    public Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        var query = (_exportQuery ?? BuildQuery()).Clone();
        query.Page = page;
        query.PageSize = pageSize;
        return FetchPageAsync(query, ct);
    }

    public string? ExportScope => ExportScopeLabel();

    public virtual (DateTime From, DateTime To)? ExportPeriod => (DateFrom, SingleDayMode ? DateFrom : DateTo);

    private string ExportScopeLabel()
    {
        var store = string.IsNullOrEmpty(SelectedStore?.Id) ? null : SelectedStore!.Name;
        if (!UsesStoreFilter || !Permissions.IsSuperAdmin) return LockedStoreName;
        if (!SupportsScope) return store ?? "All Stores";
        return SelectedScope?.Value == ReportScopes.Store && store != null ? store : SelectedScope?.Label ?? ReportScopes.CompanyLabel;
    }

    public virtual IReadOnlyList<(string, string)> ExportFilterSummary()
    {
        var items = new List<(string, string)>();
        items.Add((SingleDayMode ? "Date" : "Period", PeriodText));
        if (SelectedFinancialYear != null) items.Add(("Financial Year", SelectedFinancialYear.Name));
        items.Add((SupportsScope && Permissions.IsSuperAdmin ? "Scope" : "Store", ExportScopeLabel()));

        void AddOption(bool visible, string label, FilterOption? option)
        {
            if (visible && !string.IsNullOrEmpty(option?.Value)) items.Add((label, option!.Label));
        }
        AddOption(ShowStatusFilter, "Status", SelectedStatus);
        AddOption(ShowTypeFilters, BillTypeFilterLabel, SelectedBillType);
        AddOption(ShowTypeFilters && ShowPaymentMethodFilter, PaymentFilterLabel, SelectedPayment);
        AddOption(ShowPaymentStatusFilter, "Payment Status", SelectedPaymentStatus);
        AddOption(ShowStockStatusFilter, "Stock", SelectedStockStatus);
        if (ShowCategoryFilter && !string.IsNullOrEmpty(SelectedCategory?.Id)) items.Add(("Category", SelectedCategory!.Name));
        if (ShowSearch && !string.IsNullOrWhiteSpace(SearchText)) items.Add(("Search", SearchText.Trim()));
        return items;
    }

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);

    /// <summary>Override to true on reports whose rows are plain data worth a bare CSV (e.g. customer contacts).</summary>
    public virtual bool SupportsCsvExport => false;

    [RelayCommand]
    private Task ExportCsvAsync() =>
        SupportsCsvExport ? _exporter.ExportAsync(this, ExportFileType.Csv) : Task.CompletedTask;

    // ── Send on WhatsApp ───────────────────────────────────────────
    /// <summary>
    /// Server report type (<see cref="ReportShareConstants"/>) for reports that can be
    /// shared on WhatsApp; null hides the button. Viewing the report is the only
    /// permission needed (the server re-checks it).
    /// </summary>
    public virtual string? WhatsAppShareReportType => null;

    public bool CanShareOnWhatsApp => !string.IsNullOrEmpty(WhatsAppShareReportType);

    /// <summary>True when the search box filters the shared report's products (inventory); other reports search bills/customers, which the shared PDF does not.</summary>
    protected virtual bool ShareIncludesSearch => false;

    /// <summary>Freezes the current filter bar into a share request context (same filters as the screen).</summary>
    public ReportShareContext BuildShareContext()
    {
        var to = SingleDayMode ? DateFrom : DateTo;
        var storeId = EffectiveStoreId;
        var scope = SupportsScope
            ? SelectedScope?.Value ?? ReportShareConstants.ScopeCompany
            : (storeId != null ? ReportShareConstants.ScopeStore : ReportShareConstants.ScopeCompany);

        string? NonEmpty(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

        return new ReportShareContext
        {
            ReportType = WhatsAppShareReportType ?? string.Empty,
            ReportName = ExportTitle,
            PeriodLabel = PeriodText,
            ScopeLabel = ExportScopeLabel(),
            FinancialYearId = SelectedFinancialYear?.Id,
            Filters = new ReportShareFilters
            {
                Scope = scope,
                StoreId = storeId,
                DateFrom = DateFrom.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                DateTo = to.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                CategoryId = ShowCategoryFilter ? NonEmpty(SelectedCategory?.Id) : null,
                StockStatus = ShowStockStatusFilter ? NonEmpty(SelectedStockStatus?.Value) : null,
                Search = ShareIncludesSearch && ShowSearch ? NonEmpty(SearchText) : null,
            },
        };
    }

    protected ReportListViewModel(
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions,
        ITabularExportService exporter)
    {
        _exporter = exporter;
        _financialYearService = financialYearService;
        _storeService = storeService;
        Auth = auth;
        Permissions = permissions;

        SelectedStatus  = StatusOptions[0];
        SelectedBillType = BillTypeOptions[0];
        SelectedPayment  = PaymentOptions[0];
        SelectedPaymentStatus = PaymentStatusOptions[0];
        SelectedStockStatus = StockStatusOptions[0];
        _initializing = false;
    }

    // ═══════════════════════════════════════════════════════════
    // INIT — load FY + store scope, then first page.
    // ═══════════════════════════════════════════════════════════
    [RelayCommand]
    public async Task InitAsync()
    {
        if (UsesFinancialYear) await LoadFinancialYearsAsync();
        await LoadStoreScopeAsync();
        await ReloadAsync();
    }

    private async Task LoadFinancialYearsAsync()
    {
        try
        {
            var years = await _financialYearService.GetAllAsync();
            FinancialYears.Clear();
            foreach (var fy in years.OrderByDescending(y => y.StartDate))
                FinancialYears.Add(fy);
            SelectedFinancialYear = FinancialYears.FirstOrDefault(y => y.IsCurrent)
                                    ?? FinancialYears.FirstOrDefault();
        }
        catch { /* leave empty — report falls back to the active FY server-side */ }
    }

    private async Task LoadStoreScopeAsync()
    {
        if (!UsesStoreFilter)
        {
            // Head-office report: nothing to load, the badge names the fixed scope.
            LockedStoreName = FixedScopeLabel;
            return;
        }

        if (Permissions.IsSuperAdmin)
        {
            // One scope picker: aggregate scopes (scope-aware reports) + every store.
            SelectedScope ??= ScopeOptions.FirstOrDefault();
            try
            {
                var stores = await _storeService.GetAllAsync();
                Stores.Clear();
                StoreNames.Clear();
                Stores.Add(new StoreOption("", ReportScopes.AllStoresLabel));
                foreach (var s in stores)
                {
                    Stores.Add(new StoreOption(s.Id, s.Name));
                    StoreNames[s.Id] = s.Name;
                }
                SelectedStore = Stores.FirstOrDefault();
            }
            catch { /* picker keeps the aggregate scopes only */ }
            RebuildScopePicker();
        }
        else
        {
            // Store-scoped role — locked to their own store, no picker.
            LockedStoreName = Auth.CurrentUser?.StoreName ?? "Your Store";
            var sid = Auth.CurrentUser?.StoreId;
            if (!string.IsNullOrWhiteSpace(sid))
            {
                StoreNames.Clear();
                StoreNames[sid] = LockedStoreName;
            }
        }
    }

    /// <summary>Store id applied to every query for the current user's scope.</summary>
    protected string? EffectiveStoreId =>
        !UsesStoreFilter ? null
        : Permissions.IsSuperAdmin
            ? (string.IsNullOrEmpty(SelectedStore?.Id) ? null : SelectedStore!.Id)
            : (string.IsNullOrWhiteSpace(Auth.CurrentUser?.StoreId) ? null : Auth.CurrentUser!.StoreId);

    /// <summary>Builds the filter payload from the current bar state.</summary>
    protected ReportQuery BuildQuery() => new()
    {
        From            = DateFrom,
        To              = DateTo,
        Search          = SearchText,
        Status          = SelectedStatus?.Value,
        BillType        = ShowTypeFilters ? SelectedBillType?.Value : null,
        PaymentMethod   = ShowTypeFilters && ShowPaymentMethodFilter ? SelectedPayment?.Value : null,
        PaymentStatus   = ShowPaymentStatusFilter ? SelectedPaymentStatus?.Value : null,
        StoreId         = EffectiveStoreId,
        Scope           = SupportsScope ? (SelectedScope?.Value ?? ReportScopes.Company) : null,
        CategoryId      = ShowCategoryFilter ? (string.IsNullOrEmpty(SelectedCategory?.Id) ? null : SelectedCategory!.Id) : null,
        StockStatus     = ShowStockStatusFilter ? SelectedStockStatus?.Value : null,
        FinancialYearId = SelectedFinancialYear?.Id,
        Page            = Page,
        PageSize        = PageSize,
    };

    // When the FY changes, snap the date range to that year's bounds.
    partial void OnSelectedFinancialYearChanged(FinancialYear? value)
    {
        if (value == null) return;
        if (OpensOnToday)
        {
            // Day Book opens on a single day — today, clamped inside the chosen FY.
            var today = POS.Client.Helpers.IstDateTime.Today;
            var day = today < value.StartDay ? value.StartDay
                    : today > value.EndDay ? value.EndDay
                    : today;
            DateFrom = day;
            DateTo   = day;
            return;
        }
        DateFrom = value.StartDay;
        DateTo   = value.EndDay > POS.Client.Helpers.IstDateTime.Today && value.IsCurrent ? POS.Client.Helpers.IstDateTime.Today : value.EndDay;
    }

    /// <summary>Single-day quick jump to today, then reload.</summary>
    [RelayCommand]
    public async Task SetTodayAsync()
    {
        var d = POS.Client.Helpers.IstDateTime.Today;
        DateFrom = d;
        DateTo = d;
        Page = 1;
        await ReloadAsync();
    }

    /// <summary>Single-day quick jump to yesterday, then reload.</summary>
    [RelayCommand]
    public async Task SetYesterdayAsync()
    {
        var d = POS.Client.Helpers.IstDateTime.Today.AddDays(-1);
        DateFrom = d;
        DateTo = d;
        Page = 1;
        await ReloadAsync();
    }

    // ═══════════════════════════════════════════════════════════
    // ACTIONS
    // ═══════════════════════════════════════════════════════════
    [RelayCommand]
    public async Task ApplyFiltersAsync()
    {
        Page = 1;
        await ReloadAsync();
    }

    [RelayCommand]
    public async Task ClearFiltersAsync()
    {
        SearchText = string.Empty;
        SelectedStatus = StatusOptions[0];
        SelectedBillType = BillTypeOptions[0];
        SelectedPayment = PaymentOptions[0];
        SelectedPaymentStatus = PaymentStatusOptions[0];
        SelectedStockStatus = StockStatusOptions[0];
        if (ShowCategoryFilter) SelectedCategory = Categories.FirstOrDefault();
        if (Permissions.IsSuperAdmin && ScopePickerOptions.Count > 0)
            SelectedScopePick = ScopePickerOptions.First(o => o.IsSelectable);
        if (SelectedFinancialYear != null) OnSelectedFinancialYearChanged(SelectedFinancialYear);
        ResetExtraFilters();
        Page = 1;
        await ReloadAsync();
    }

    /// <summary>Screen-specific filters that "Clear" resets along with the shared ones.</summary>
    protected virtual void ResetExtraFilters() { }

    [RelayCommand]
    public async Task RefreshAsync() => await ReloadAsync();

    [RelayCommand]
    public async Task NextPageAsync()
    {
        if (!CanNext) return;
        Page++;
        await ReloadAsync();
    }

    [RelayCommand]
    public async Task PrevPageAsync()
    {
        if (!CanPrev) return;
        Page--;
        await ReloadAsync();
    }

    /// <summary>Loads the current page; concrete reports fetch + map their rows here.</summary>
    protected async Task ReloadAsync()
    {
        SetBusy(true, "Loading…");
        try
        {
            await LoadAsync();
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
        finally
        {
            SetBusy(false, string.Empty);
            RaisePaginationChanged();
        }
    }

    /// <summary>Apply a paged result to the shared pagination state.</summary>
    protected void ApplyPaging<T>(PagedResponse<T> paged)
    {
        TotalCount = paged.TotalCount;
        TotalPages = Math.Max(1, paged.TotalPages);
        Page = paged.Page <= 0 ? Page : paged.Page;
    }

    private void RaisePaginationChanged()
    {
        OnPropertyChanged(nameof(CanPrev));
        OnPropertyChanged(nameof(CanNext));
        OnPropertyChanged(nameof(PageInfo));
    }

    /// <summary>Concrete reports fetch their service, map rows, set <see cref="ResultTotal"/>.</summary>
    protected abstract Task LoadAsync();
}
