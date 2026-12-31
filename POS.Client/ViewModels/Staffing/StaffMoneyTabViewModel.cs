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
using POS.Client.ViewModels.Export;

namespace POS.Client.ViewModels.Staffing;

/// <summary>One total card; clicking it filters the list to that kind.</summary>
public sealed partial class MoneyTile : ObservableObject
{
    public MoneyTile(string kind, string label) => (Kind, Label) = (kind, label);

    public string Kind { get; }
    public string Label { get; }

    [ObservableProperty] private string _amountLabel = "—";
    [ObservableProperty] private bool _isActive;
    /// <summary>Hidden when the user may not see this kind.</summary>
    [ObservableProperty] private bool _isVisible = true;
}

/// <summary>A choice of the person filter.</summary>
public sealed record MoneyPersonOption(string Id, string Name);

/// <summary>Money History tab of the Staff screen: all money between the business and its staff.</summary>
public partial class StaffMoneyTabViewModel : BaseViewModel, IStaffHubTab, IExportableList
{
    private const string AllStaffLabel = "All staff";

    private readonly IStaffMoneyService _money;
    private readonly IStaffService _staffService;
    private readonly IStaffSettlementService _settlements;
    private readonly ICashBankService _cashBank;
    private readonly ISalarySlipLauncher _slips;
    private readonly IPermissionService _permissions;
    private readonly ITabularExportService _exporter;
    private readonly Func<DateTime> _today;

    private StaffHubFilter _filter = new(null, string.Empty);
    private bool _personsLoaded;
    private bool _settingUp;
    private int _totalsVersion;

    // What the running export asks for, and its totals.
    private StaffMoneyQuery? _exportQuery;
    private string _exportSearch = string.Empty;
    private List<StaffMoneyRow>? _exportSearched;

    public event Action? Changed;

    /// <summary>Opens the Receive Back window; true when money was recorded. Replaceable for tests.</summary>
    public Func<StaffBalance, bool> ShowReceiveBack { get; set; }
    /// <summary>A message the user must see (message, title); replaceable for tests.</summary>
    public Action<string, string> Warn { get; set; } = DialogService.Warning;

    public StaffMoneyTabViewModel(IStaffMoneyService money, IStaffService staffService,
        IStaffSettlementService settlements, ICashBankService cashBank, ISalarySlipLauncher slips,
        IPermissionService permissions, ITabularExportService exporter, Func<DateTime>? today = null)
    {
        _money = money;
        _staffService = staffService;
        _settlements = settlements;
        _cashBank = cashBank;
        _slips = slips;
        _permissions = permissions;
        _exporter = exporter;
        _today = today ?? (() => IstDateTime.Today);
        ShowReceiveBack = ShowReceiveBackWindow;

        List = new PagedListState<StaffMoneyRow>(FetchAsync);
        Tiles = StaffMoneyConstants.Kinds.Select(k => new MoneyTile(k.Kind, k.Label)).ToList();
        Persons.Add(new MoneyPersonOption(string.Empty, AllStaffLabel));
        _selectedPerson = Persons[0];
        _fromDate = AttendanceDayCodes.MonthStart(Today);
        _toDate = Today;
    }

    public DateTime Today => _today().Date;
    public PagedListState<StaffMoneyRow> List { get; }
    public IReadOnlyList<MoneyTile> Tiles { get; }
    public ObservableCollection<MoneyPersonOption> Persons { get; } = new();

    [ObservableProperty] private DateTime _fromDate;
    [ObservableProperty] private DateTime _toDate;
    [ObservableProperty] private MoneyPersonOption? _selectedPerson;

    public bool CanSeePersons => _permissions.CanRead(AppModules.Staff);
    private bool CanReceive => _permissions.CanUpdate(AppModules.StaffSalary);
    private bool CanSlip => _permissions.CanRead(AppModules.StaffSalary);

    private string Search => _filter.Search.Trim();
    private string? Kind => Tiles.FirstOrDefault(t => t.IsActive)?.Kind;

    private StaffMoneyQuery Query => new(FromDate, ToDate,
        string.IsNullOrEmpty(SelectedPerson?.Id) ? null : SelectedPerson!.Id, Kind, _filter.StoreId);

    /// <summary>The load started by the last filter change.</summary>
    public Task Loading { get; private set; } = Task.CompletedTask;

    public async Task ShowAsync(StaffHubFilter filter)
    {
        var otherStore = filter.StoreId != _filter.StoreId;
        if (otherStore || filter.Search != _filter.Search) List.ResetPage();
        _filter = filter;
        if (otherStore || !_personsLoaded) await LoadPersonsAsync();
        await RefreshAsync();
    }

    public Task RefreshAsync() => Loading = List.ReloadAsync();

    // A filter changed: back to page 1.
    private void Reload()
    {
        if (_settingUp) return;
        List.ResetPage();
        Loading = List.ReloadAsync();
    }

    partial void OnFromDateChanged(DateTime value)
    {
        if (value > ToDate) ToDate = value; // reloads
        else Reload();
    }

    partial void OnToDateChanged(DateTime value)
    {
        if (value < FromDate) FromDate = value; // reloads
        else Reload();
    }

    partial void OnSelectedPersonChanged(MoneyPersonOption? value) => Reload();

    private void SetRange(DateTime from, DateTime to)
    {
        _settingUp = true;
        FromDate = from;
        ToDate = to;
        _settingUp = false;
        Reload();
    }

    [RelayCommand]
    private void ThisMonth() => SetRange(AttendanceDayCodes.MonthStart(Today), Today);

    [RelayCommand]
    private void LastMonth()
    {
        var month = AttendanceDayCodes.MonthStart(Today).AddMonths(-1);
        SetRange(month, month.AddMonths(1).AddDays(-1));
    }

    /// <summary>Click a total to filter by it, click again to clear.</summary>
    [RelayCommand]
    private void ToggleKind(MoneyTile? tile)
    {
        if (tile == null) return;
        var activate = !tile.IsActive;
        foreach (var other in Tiles) other.IsActive = false;
        tile.IsActive = activate;
        Reload();
    }

    private async Task LoadPersonsAsync()
    {
        _personsLoaded = true;
        if (!CanSeePersons) return;
        var keep = SelectedPerson?.Id;
        var storeId = _filter.StoreId;
        try
        {
            var paged = await _staffService.GetPagedAsync(1, StaffMoneyConstants.PersonPickerSize, storeId: storeId);
            if (storeId != _filter.StoreId) return;
            _settingUp = true;
            while (Persons.Count > 1) Persons.RemoveAt(1);
            foreach (var s in paged.Items) Persons.Add(new MoneyPersonOption(s.Id, s.Name));
            SelectedPerson = Persons.FirstOrDefault(p => p.Id == keep) ?? Persons[0];
        }
        catch { _personsLoaded = false; /* the list still shows everyone */ }
        finally { _settingUp = false; }
    }

    private async Task<PagedResponse<StaffMoneyRow>> FetchAsync(int page, int pageSize)
    {
        var version = ++_totalsVersion;
        var query = Query;
        var search = Search;
        var (rows, total, totals) = search.Length == 0
            ? await FetchPageAsync(query, page, pageSize)
            : await FetchSearchedAsync(query, search);

        if (version == _totalsVersion) ShowTotals(totals);
        var canReceive = CanReceive;
        var canSlip = CanSlip;
        foreach (var row in rows) row.ApplyRights(canReceive, canSlip);
        return new PagedResponse<StaffMoneyRow>
        {
            Items = rows,
            TotalCount = total,
            Page = page,
            PageSize = search.Length == 0 ? pageSize : Math.Max(1, total),
        };
    }

    private async Task<(List<StaffMoneyRow> Rows, int Total, StaffMoneyTotals Totals)> FetchPageAsync(
        StaffMoneyQuery query, int page, int pageSize)
    {
        var data = await _money.GetAsync(query, page, pageSize);
        // The cards always show every kind, also while one of them filters the list.
        var totals = query.Kind == null ? data.Totals : (await _money.GetAsync(query with { Kind = null }, 1, 1)).Totals;
        return (data.Rows, data.Total, totals);
    }

    // The server cannot search, so the whole period is read and filtered here.
    private async Task<(List<StaffMoneyRow> Rows, int Total, StaffMoneyTotals Totals)> FetchSearchedAsync(
        StaffMoneyQuery query, string search)
    {
        var all = await ReadAllAsync(query with { Kind = null }, search);
        var rows = all.Where(r => query.Kind == null || r.Kind == query.Kind).ToList();
        return (rows, rows.Count, StaffMoneyTotals.Of(all));
    }

    private async Task<List<StaffMoneyRow>> ReadAllAsync(StaffMoneyQuery query, string search)
    {
        var loaded = await ExportPageLoop.LoadAllAsync(async (page, _) =>
        {
            var data = await _money.GetAsync(query, page, StaffMoneyConstants.FullPageSize);
            return new ExportPage(data.Rows.Cast<object>().ToList(), data.Total);
        }, ExportLimits.MaxRowsExcel);
        return loaded.Rows.Cast<StaffMoneyRow>()
            .Where(r => r.Staff.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                        || r.Staff.StaffCode.Contains(search, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    private void ShowTotals(StaffMoneyTotals totals)
    {
        foreach (var tile in Tiles)
        {
            var amount = totals.For(tile.Kind);
            tile.IsVisible = amount != null;
            tile.AmountLabel = amount is { } value ? ExportFormatting.FormatInr(value) : "—";
        }
    }

    // ── Row actions ─────────────────────────────────────────────────
    [RelayCommand]
    private Task ReceiveBackAsync(StaffMoneyRow? row) => RunExclusiveAsync(async () =>
    {
        if (row is not { ShowReceiveBack: true } || !CanReceive) return;
        try
        {
            var balances = await _settlements.GetBalancesAsync(row.Staff.Name, onlyOpen: false);
            var balance = balances.FirstOrDefault(b => b.StaffId == row.Staff.Id);
            if (balance is not { HasCredit: true })
            {
                Warn(StaffSettlementConstants.NoCredit, "Receive Back");
                return;
            }
            if (!ShowReceiveBack(balance)) return;
        }
        catch (Exception ex)
        {
            Warn(ex.Message, "Receive Back");
            return;
        }
        await RefreshAsync();
        Changed?.Invoke();
    });

    private bool ShowReceiveBackWindow(StaffBalance balance)
    {
        var window = new Views.Staff.StaffSettlementWindow(_settlements, _cashBank, balance, receiveMode: true)
        {
            Owner = System.Windows.Application.Current.MainWindow,
        };
        return window.ShowDialog() == true;
    }

    [RelayCommand]
    private async Task SlipAsync(StaffMoneyRow? row)
    {
        if (row is not { ShowSlip: true }) return;
        try { await _slips.ShowAsync(row.SourceId!); }
        catch (Exception ex) { Warn(ex.Message, "Payslip"); }
    }

    // ── Export (Excel / PDF) ────────────────────────────────────────
    public bool CanExport => StaffMoneyRights.CanExport(_permissions);
    public string ExportTitle => "Staff Money History";
    public (DateTime From, DateTime To)? ExportPeriod => (FromDate, ToDate);

    public IReadOnlyList<ExportColumn> ExportColumns { get; } = ExportColumnBuilder.For<StaffMoneyRow>()
        .Text("Date", r => r.DateLabel)
        .Text("Staff", r => r.Staff.Name)
        .Text("Code", r => r.Staff.StaffCode)
        .Text("Kind", r => r.KindLabel)
        .Text("Direction", r => r.IsIn ? "Money in" : r.IsOut ? "Money out" : "No money")
        .Currency("Amount", r => r.Amount)
        .Text("Account / Method", r => r.ViaLabel)
        .Text("Reference", r => r.Reference)
        .Text("Note", r => r.Note)
        .Text("By", r => r.ByName)
        .Build();

    public void BeginExport()
    {
        _exportQuery = Query;
        _exportSearch = Search;
        _exportSearched = null;
    }

    public async Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        var query = _exportQuery ?? Query;
        if (_exportSearch.Length == 0)
        {
            var data = await _money.GetAsync(query, page, pageSize);
            return new ExportPage(data.Rows.Cast<object>().ToList(), data.Total);
        }
        _exportSearched ??= (await ReadAllAsync(query, _exportSearch)).ToList();
        return new ExportPage(_exportSearched.Skip((page - 1) * pageSize).Take(pageSize).Cast<object>().ToList(),
            _exportSearched.Count);
    }

    public IReadOnlyList<(string, string)> ExportFilterSummary()
    {
        var list = new List<(string, string)>
        {
            ("From", FromDate.ToString(ExportFormatting.DateFormat)),
            ("To", ToDate.ToString(ExportFormatting.DateFormat)),
        };
        if (!string.IsNullOrEmpty(SelectedPerson?.Id)) list.Add(("Staff", SelectedPerson!.Name));
        if (Kind is { } kind) list.Add(("Kind", StaffMoneyConstants.KindLabel(kind)));
        if (Search.Length > 0) list.Add(("Search", Search));
        return list;
    }

    // The totals of the cards, printed above the rows.
    public IReadOnlyList<ExportSection> ExportSections() => new[]
    {
        new ExportSection("Totals", Tiles.Where(t => t.IsVisible).Select(t => (t.Label, t.AmountLabel)).ToList()),
    };

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
