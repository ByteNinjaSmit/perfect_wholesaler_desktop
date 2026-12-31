using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;

namespace POS.Client.ViewModels.Staffing;

/// <summary>Salary tab ▸ Incentives: the list, set / edit in a window, settle.</summary>
public partial class StaffIncentivesViewModel : BaseViewModel, IExportableList
{
    private const int FetchSize = 100;
    private const int PastMonths = 12;

    private readonly IStaffIncentiveService _incentives;
    private readonly IStaffDialogs _dialogs;
    private readonly IPermissionService _permissions;
    private readonly ITabularExportService _exporter;

    private List<StaffIncentive> _all = new();
    private StaffHubFilter _filter = new(null, string.Empty);
    private bool _loaded;
    private int _loadVersion;

    public sealed record MonthFilter(string? Key, string Label);

    public IReadOnlyList<MonthFilter> MonthFilters { get; }
    public ObservableCollection<StaffIncentive> Rows { get; } = new();

    [ObservableProperty] private MonthFilter _selectedMonth;
    [ObservableProperty] private bool _pendingOnly;
    [ObservableProperty] private string _totalText = string.Empty;
    [ObservableProperty] private string _emptyText = string.Empty;

    public bool CanView => _permissions.CanRead(AppModules.StaffIncentive);
    public bool CanCreate => _permissions.CanCreate(AppModules.StaffIncentive);
    public bool CanUpdate => _permissions.CanUpdate(AppModules.StaffIncentive);

    public event Action? Changed;

    public StaffIncentivesViewModel(IStaffIncentiveService incentives, IStaffDialogs dialogs,
        IPermissionService permissions, ITabularExportService exporter)
    {
        _incentives = incentives;
        _dialogs = dialogs;
        _permissions = permissions;
        _exporter = exporter;

        var current = AttendanceDayCodes.MonthStart(IstDateTime.Today);
        MonthFilters = new[] { new MonthFilter(null, "All months") }
            .Concat(Enumerable.Range(0, PastMonths + 1).Select(i => current.AddMonths(-i))
                .Select(m => new MonthFilter(StaffDates.MonthKey(m), StaffDates.Month(m))))
            .ToList();
        _selectedMonth = MonthFilters[0];
    }

    public Task ShowAsync(StaffHubFilter filter)
    {
        var sameStore = _loaded && filter.StoreId == _filter.StoreId;
        _filter = filter;
        if (!CanView) return Task.CompletedTask;
        if (!sameStore) return LoadAsync();
        Arrange();
        return Task.CompletedTask;
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    public Task RefreshAsync() => CanView ? LoadAsync() : Task.CompletedTask;

    partial void OnSelectedMonthChanged(MonthFilter value)
    {
        if (_loaded) _ = LoadAsync();
    }

    partial void OnPendingOnlyChanged(bool value)
    {
        if (_loaded) _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        var version = ++_loadVersion;
        ClearError();
        try
        {
            // Every matching record: the search box filters on screen.
            var all = new List<StaffIncentive>();
            for (var page = 1; ; page++)
            {
                var paged = await FetchAsync(page, FetchSize);
                all.AddRange(paged.Items);
                if (paged.Items.Count == 0 || all.Count >= paged.TotalCount) break;
            }
            if (version != _loadVersion) return;
            _all = all;
            _loaded = true;
            Arrange();
        }
        catch (Exception ex) { if (version == _loadVersion) SetError(ex.Message); }
    }

    private Task<DTOs.PagedResponse<StaffIncentive>> FetchAsync(int page, int pageSize) =>
        _incentives.GetPagedAsync(page, pageSize, month: SelectedMonth.Key,
            settled: PendingOnly ? false : null, storeId: _filter.StoreId);

    private void Arrange()
    {
        var term = _filter.Search.Trim();
        Rows.Clear();
        foreach (var i in _all.Where(i => term.Length == 0
                     || i.StaffName.Contains(term, StringComparison.OrdinalIgnoreCase)))
            Rows.Add(i);
        TotalText = $"{Rows.Count} records · payout {ExportFormatting.FormatInr(Rows.Sum(r => r.ComputedAmount))}";
        EmptyText = Rows.Count > 0 ? string.Empty : _all.Count > 0 ? "No match." : "No incentives yet.";
    }

    private async Task SavedAsync()
    {
        await LoadAsync();
        Changed?.Invoke();
    }

    [RelayCommand]
    private Task AddAsync() => CanCreate && _dialogs.SetIncentive(null) ? SavedAsync() : Task.CompletedTask;

    [RelayCommand]
    private Task EditAsync(StaffIncentive? incentive) =>
        incentive != null && CanCreate && _dialogs.EditIncentive(incentive) ? SavedAsync() : Task.CompletedTask;

    [RelayCommand]
    private Task SettleAsync(StaffIncentive? incentive) => RunExclusiveAsync(async () =>
    {
        if (incentive == null) return;
        ClearError();
        if (!CanUpdate) { SetError("You don't have permission to settle incentives."); return; }
        if (incentive.Settled) { SetError("Incentive already settled."); return; }
        if (!_dialogs.Confirm(
                $"Settle incentive of {ExportFormatting.FormatInr(incentive.ComputedAmount)} for {incentive.StaffName} ({incentive.Month})?",
                "Settle Incentive"))
            return;

        try
        {
            var result = await _incentives.SettleAsync(incentive.Id);
            if (!result.Success) { SetError(result.Message.Length > 0 ? result.Message : "Settle failed."); return; }
        }
        catch (Exception ex) { SetError(ex.Message); }
        await SavedAsync();
    });

    // ── Export (Excel / PDF) ───────────────────────────────────────
    public bool CanExport => _permissions.CanExport(AppModules.StaffIncentive);

    public string ExportTitle => "Staff Incentives";

    public IReadOnlyList<ExportColumn> ExportColumns { get; } = ExportColumnBuilder.For<StaffIncentive>()
        .Text("Month", i => i.Month)
        .Text("Staff", i => i.StaffName)
        .Currency("Target", i => i.Target, ExportTotal.Sum)
        .Currency("Achievement", i => i.Achievement, ExportTotal.Sum)
        .Percent("Bonus %", i => i.BonusPercent)
        .Currency("Bonus Flat", i => i.BonusFlat, ExportTotal.Sum)
        .Currency("Payout", i => i.ComputedAmount, ExportTotal.Sum)
        .Text("Status", i => i.StatusLabel)
        .Build();

    private List<StaffIncentive> _exportRows = new();

    public void BeginExport() => _exportRows = Rows.ToList();

    public IReadOnlyList<(string, string)> ExportFilterSummary()
    {
        var list = new List<(string, string)>();
        if (SelectedMonth.Key != null) list.Add(("Month", SelectedMonth.Label));
        if (PendingOnly) list.Add(("Status", "Pending only"));
        if (_filter.Search.Trim().Length > 0) list.Add(("Search", _filter.Search.Trim()));
        return list;
    }

    public Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct) =>
        Task.FromResult(new ExportPage(
            _exportRows.Skip((page - 1) * pageSize).Take(pageSize).Cast<object>().ToList(), _exportRows.Count));

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
