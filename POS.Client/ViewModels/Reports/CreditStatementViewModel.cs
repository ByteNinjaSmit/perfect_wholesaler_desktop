using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Reports ▸ Credit Statement: who owes us, whom we owe, since when, and (History) through which Cash &amp; Bank
/// account credits were settled. Outstanding is all-time; only History has a date range. Receive / Pay / Statement
/// reuse the existing windows (<see cref="CreditStatementActions"/>).
/// </summary>
public sealed partial class CreditStatementViewModel : ReportListViewModel
{
    private readonly ICreditStatementService _service;
    private readonly CreditStatementActions _actions;
    private const int MaxSearchLength = 100;
    private int _loadVersion;
    private string? _selectedKey;
    private bool _ready;

    public ObservableCollection<CreditStatementRow> Rows { get; } = new();
    [ObservableProperty] private CreditStatementRow? _selectedRow;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Ageing), nameof(AgeingCaption), nameof(NetAmount), nameof(NetCaption),
        nameof(NetIsPayable), nameof(ReceivableAccountsText), nameof(PayableAccountsText))]
    private CreditStatementSummary _summary = new();

    /// <summary>Totals of the rows on this page.</summary>
    [ObservableProperty] private string _footerText = string.Empty;

    public IReadOnlyList<CreditTab> Tabs { get; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHistoryTab), nameof(IsAccountsTab), nameof(IsStatsTab), nameof(ShowDateRange), nameof(ShowSearch),
        nameof(CanExport), nameof(ActiveFilterCount), nameof(MoreFiltersText))]
    private CreditTab _selectedTab = null!;

    public IReadOnlyList<CreditChip> DirectionChips { get; } = new[]
    {
        new CreditChip("Everything", CreditStatementConstants.DirectionAll),
        new CreditChip("To Receive", CreditStatementConstants.Receivable),
        new CreditChip("To Pay", CreditStatementConstants.Payable),
    };

    public IReadOnlyList<FilterOption> SortOptions { get; } = new FilterOption[]
    {
        new("Biggest amount first", CreditStatementConstants.SortOutstanding),
        new("Oldest first", CreditStatementConstants.SortOldest),
        new("Name", CreditStatementConstants.SortName),
        new("Last payment", CreditStatementConstants.SortLastPayment),
    };
    [ObservableProperty] private FilterOption _selectedSort = null!;

    public CreditAccountDetailState Detail { get; }
    public CreditListState ListState { get; }
    public CreditStatsState Stats { get; }

    private string Direction => DirectionChips.First(c => c.IsActive).Value;
    private string ScopeValue => SelectedScope?.Value ?? ReportScopes.Company;

    // ── Base report overrides ──────────────────────────────────
    protected override string ModuleKey => AppModules.Sales;
    public override bool SupportsScope => true;
    public override bool ShowFinancialYearFilter => false;
    protected override bool UsesFinancialYear => false;
    public override bool ShowTypeFilters => false;
    public override bool ShowStatusFilter => false;
    public override bool CanChooseFields => false;
    public override bool ShowDateRange => IsHistoryTab;
    public override bool ShowSearch => !IsStatsTab;
    public override bool ShowClearButton => false;   // one Clear, beside the filter chips

    public bool IsHistoryTab => SelectedTab?.Kind == CreditStatementConstants.TabHistory;
    public bool IsStatsTab => SelectedTab?.Kind == CreditStatementConstants.TabStats;
    public bool IsAccountsTab => !IsHistoryTab && !IsStatsTab;

    /// <summary>The Store column only when the list can span several locations.</summary>
    public bool ShowStoreColumnForRows =>
        Permissions.IsCentralUser && string.IsNullOrEmpty(SelectedStore?.Id) && ScopeValue != ReportScopes.Warehouse;

    // ── Summary cards ──────────────────────────────────────────
    /// <summary>Ageing follows the direction shown: payables only when nothing is (or is shown as) receivable.</summary>
    private bool AgeingIsPayable =>
        Direction == CreditStatementConstants.Payable
        || (Direction == CreditStatementConstants.DirectionAll && Summary.ToReceive <= 0m && Summary.ToPay > 0m);

    public CreditAgeBuckets Ageing => AgeingIsPayable ? Summary.Ageing.Payable : Summary.Ageing.Receivable;
    public string AgeingCaption => AgeingIsPayable ? "To pay, by age in days" : "To receive, by age in days";
    public decimal NetAmount => Math.Abs(Summary.Net);
    public bool NetIsPayable => Summary.Net < 0m;
    public string NetCaption => NetIsPayable ? "Net: you will pay" : "Net: you will get";
    public string ReceivableAccountsText => AccountsText(Summary.ReceivableAccounts);
    public string PayableAccountsText => AccountsText(Summary.PayableAccounts);
    private static string AccountsText(int count) => count == 1 ? "1 account" : $"{count} accounts";

    /// <summary>Set by the view: opens the requested window; true when the list should be reloaded.</summary>
    public Func<CreditWindowRequest, bool>? ShowWindow { get; set; }

    public CreditStatementViewModel(
        ICreditStatementService service,
        CreditStatementActions actions,
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions,
        ITabularExportService exporter)
        : base(financialYearService, storeService, auth, permissions, exporter)
    {
        _service = service;
        _actions = actions;
        Detail = new CreditAccountDetailState(service);
        ListState = new CreditListState(RefreshCommand);
        Stats = new CreditStatsState(service, kind => CreditStatementActions.TypeLabel(kind, Permissions),
            new CreditListState(RefreshCommand));
        Tabs = BuildTabs(permissions);
        SelectedTab = Tabs[0];
        SelectedTab.IsActive = true;
        DirectionChips[0].IsActive = true;
        InitFilters();
        _ready = true;
    }

    private static IReadOnlyList<CreditTab> BuildTabs(IPermissionService permissions)
    {
        var franchise = permissions?.IsCentralUser == false ? CreditStatementConstants.HeadOfficeType : CreditStatementConstants.FranchiseType;
        var tabs = new[]
        {
            new CreditTab(CreditStatementConstants.KindAll, CreditStatementConstants.AllTab),
            new CreditTab(CreditStatementConstants.TabStats, CreditStatementConstants.StatsTab),
            new CreditTab(CreditStatementConstants.KindCustomer, CreditStatementConstants.CustomersTab),
            new CreditTab(CreditStatementConstants.KindFranchise, franchise),
            new CreditTab(CreditStatementConstants.KindSupplier, CreditStatementConstants.SuppliersTab),
            new CreditTab(CreditStatementConstants.KindStaff, CreditStatementConstants.StaffTab),
            new CreditTab(CreditStatementConstants.KindExpense, CreditStatementConstants.ExpensesTab),
            new CreditTab(CreditStatementConstants.TabHistory, CreditStatementConstants.HistoryTab),
        };
        // Until the first reply names the allowed kinds, show the ones the role can read (no flash of hidden tabs).
        if (permissions != null)
            foreach (var tab in tabs.Where(t => CreditStatementConstants.AccountKinds.Contains(t.Kind)))
                tab.IsVisible = CreditStatementActions.CanReadSection(tab.Kind, permissions);
        return tabs;
    }

    // ── Filters ────────────────────────────────────────────────
    [RelayCommand]
    private Task SelectTabAsync(CreditTab? tab)
    {
        if (tab == null || tab == SelectedTab) return Task.CompletedTask;
        SelectedTab.IsActive = false;
        SelectedTab = tab;
        tab.IsActive = true;
        return ReloadFromFirstPageAsync();
    }

    [RelayCommand]
    private Task SelectDirectionAsync(CreditChip? chip)
    {
        if (chip == null || chip.IsActive) return Task.CompletedTask;
        foreach (var c in DirectionChips) c.IsActive = c == chip;
        return ReloadFromFirstPageAsync();
    }

    private Task ReloadFromFirstPageAsync()
    {
        Page = 1;
        return ReloadAsync();
    }

    // ── Load ───────────────────────────────────────────────────
    protected override Task LoadAsync()
    {
        // A head-office user without a store is not locked to "Your Store".
        if (!Permissions.IsSuperAdmin && Permissions.IsCentralUser) LockedStoreName = ReportScopes.CompanyLabel;
        OnPropertyChanged(nameof(ShowStoreColumnForRows));
        if (IsStatsTab) return LoadStatsAsync();
        return IsHistoryTab ? LoadHistoryAsync() : LoadAccountsAsync();
    }

    private async Task LoadStatsAsync()
    {
        var stats = await Stats.LoadAsync(new CreditStatsQuery(ScopeValue, EffectiveStoreId));
        // Without filters the Stats figures are the tab amounts too (keeps them right after a scope change).
        if (stats != null && ActiveFilterCount == 0 && _status == CreditStatementConstants.StatusOpen) ShowTabAmounts(stats.ByKind);
    }

    private CreditStatementQuery AccountsQuery(ReportQuery query)
    {
        TryReadAmounts(out var min, out var max, out var idle, out _);
        return new()
        {
            Scope = query.Scope,
            StoreId = query.StoreId,
            Kind = SelectedTab.Kind,
            Direction = Direction,
            Status = _status,
            Search = query.Search,
            Sort = SelectedSort.Value,
            Age = SelectedAge.Value,
            MinAmount = min,
            MaxAmount = max,
            IdleDays = idle,
            Page = query.Page,
            Limit = query.PageSize,
        };
    }

    private async Task LoadAccountsAsync()
    {
        var version = ++_loadVersion;
        ListState.Start();
        if (!TryReadAmounts(out _, out _, out _, out var invalid))
        {
            ShowRows(Array.Empty<CreditStatementRow>());
            ListState.Failed(invalid);
            return;
        }
        CreditStatementResult result;
        try
        {
            result = await _service.GetAsync(AccountsQuery(BuildQuery()));
        }
        catch (Exception ex)
        {
            if (version != _loadVersion) return;
            ShowRows(Array.Empty<CreditStatementRow>());
            Summary = new CreditStatementSummary();
            TotalCount = 0;
            TotalPages = 1;
            ListState.Failed(ex.Message);
            return;
        }
        if (version != _loadVersion) return;

        ApplyKinds(result);
        // The open tab is no longer allowed (e.g. suppliers after picking a store): fall back to All.
        if (!SelectedTab.IsVisible)
        {
            await SelectTabAsync(Tabs[0]);
            return;
        }

        Summary = result.Summary;
        TotalCount = result.Total;
        TotalPages = Math.Max(1, result.TotalPages);
        Page = result.Page <= 0 ? Page : result.Page;
        ShowRows(result.Rows);
        ListState.Loaded(Rows.Count, ActiveFilterCount > 0 ? CreditStatementFilters.NoMatchEmpty
            : _status == CreditStatementConstants.StatusOpen ? CreditStatementConstants.NothingOutstandingEmpty
            : CreditStatementConstants.NoAccountsEmpty);
    }

    /// <summary>Show the page and keep the selected account (the key stays the same across reloads).</summary>
    private void ShowRows(IReadOnlyList<CreditStatementRow> rows)
    {
        var keep = _selectedKey;
        SelectedRow = null;
        Rows.Clear();
        foreach (var row in rows)
        {
            row.TypeLabel = CreditStatementActions.TypeLabel(row.Kind, Permissions);
            row.SettleLabel = CreditStatementActions.SettleLabel(row);
            row.CanSettleNow = CreditStatementActions.CanSettle(row, Permissions);
            row.CanViewStatement = CreditStatementActions.CanViewStatement(row, Permissions);
            Rows.Add(row);
        }
        FooterText = $"On this page:  To receive Rs. {Rows.Where(r => r.IsReceivable).Sum(r => r.Outstanding):N2}"
                     + $"   |   To pay Rs. {Rows.Where(r => r.IsPayable).Sum(r => r.Outstanding):N2}";
        SelectedRow = Rows.FirstOrDefault(r => r.Key == keep) ?? Rows.FirstOrDefault();
    }

    private void ApplyKinds(CreditStatementResult result)
    {
        foreach (var tab in Tabs.Where(t => CreditStatementConstants.AccountKinds.Contains(t.Kind)))
            tab.IsVisible = result.Kinds.Contains(tab.Kind);
        ShowTabAmounts(result.Summary.ByKind);
        RebuildKindOptions(result.Kinds);
        OnPropertyChanged(nameof(CanExport));
    }

    private void ShowTabAmounts(IReadOnlyCollection<CreditKindTotal> byKind)
    {
        Tabs[0].SetAmounts(byKind.Sum(k => k.Receivable), byKind.Sum(k => k.Payable));
        foreach (var tab in Tabs.Where(t => CreditStatementConstants.AccountKinds.Contains(t.Kind)))
        {
            var totals = byKind.FirstOrDefault(k => k.Kind == tab.Kind);
            tab.SetAmounts(totals?.Receivable ?? 0m, totals?.Payable ?? 0m);
        }
    }

    /// <summary>Stats "Top 5" double click: that account on its own tab, searched by name so it is on screen.</summary>
    [RelayCommand]
    private Task OpenAccountAsync(CreditTopAccount? account)
    {
        var tab = Tabs.FirstOrDefault(t => t.Kind == account?.Kind && t.IsVisible);
        if (account == null || tab == null) return Task.CompletedTask;
        ResetExtraFilters();
        SearchText = account.Name.Length > MaxSearchLength ? account.Name[..MaxSearchLength] : account.Name;
        _selectedKey = account.Key;
        return SelectTabAsync(tab);
    }

    partial void OnSelectedRowChanged(CreditStatementRow? value)
    {
        if (value == null)
        {
            Detail.Clear();
            return;
        }
        _selectedKey = value.Key;
        _ = Detail.LoadAsync(value, ScopeValue, EffectiveStoreId);
    }

    // ── Row actions ────────────────────────────────────────────
    [RelayCommand]
    private Task SettleAsync(CreditStatementRow? row) =>
        OpenAsync(row, r => _actions.BuildSettleAsync(r, ScopeValue, EffectiveStoreId));

    [RelayCommand]
    private Task StatementAsync(CreditStatementRow? row) => OpenAsync(row, _actions.BuildStatementAsync);

    [RelayCommand]
    private Task ViewAsync(CreditStatementRow? row) => OpenAsync(row, r =>
    {
        var detail = new CreditAccountDetailState(_service);
        _ = detail.LoadAsync(r, ScopeValue, EffectiveStoreId);
        return Task.FromResult<CreditWindowRequest?>(new AccountDetailRequest(detail));
    });

    /// <summary>One window at a time; the list is reloaded when the window may have changed something.</summary>
    private async Task OpenAsync(CreditStatementRow? row, Func<CreditStatementRow, Task<CreditWindowRequest?>> build)
    {
        row ??= SelectedRow;
        if (row == null) return;
        await RunExclusiveAsync(async () =>
        {
            try
            {
                var request = await build(row);
                if (request != null && ShowWindow?.Invoke(request) == true) await ReloadAsync();
            }
            catch (Exception ex) { DialogService.Error(ex.Message, CreditStatementConstants.Title); }
        });
    }
}
