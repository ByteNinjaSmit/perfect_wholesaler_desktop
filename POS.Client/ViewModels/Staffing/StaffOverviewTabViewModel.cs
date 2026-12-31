using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;

namespace POS.Client.ViewModels.Staffing;

/// <summary>The clickable number tiles of the Staff tab.</summary>
public enum StaffTile
{
    None,
    Present,
    Absent,
    SalaryDue,
    Advance,
}

/// <summary>"Staff" tab: tiles, one row per person with today and the money, and the person's panel.</summary>
public partial class StaffOverviewTabViewModel : BaseViewModel, IStaffHubTab, IExportableList
{
    private const string AllRoles = "";

    private readonly IStaffOverviewService _overview;
    private readonly StaffActionRunner _runner;
    private readonly IAuthService _auth;
    private readonly ITabularExportService _exporter;
    private readonly StaffScreenPreferences _preferences;

    private List<StaffListItem> _items = new();
    private StaffHubFilter _filter = new(null, string.Empty);
    private bool _loaded;
    private bool _arranging;
    private int _loadVersion;

    public StaffPersonPanelViewModel Panel { get; }
    public ObservableCollection<StaffListItem> Rows { get; } = new();

    public IReadOnlyList<StaffEnums.Option> StatusOptions { get; } = new[]
    {
        new StaffEnums.Option { Value = StaffHub.StatusActive, Label = "Active" },
        new StaffEnums.Option { Value = StaffHub.StatusLeft, Label = "Left" },
        new StaffEnums.Option { Value = StaffHub.StatusAll, Label = "All" },
    };

    public ObservableCollection<StaffEnums.Option> RoleOptions { get; } = new();

    [ObservableProperty] private StaffEnums.Option _status;
    [ObservableProperty] private StaffEnums.Option? _role;
    [ObservableProperty] private bool _showRoleFilter;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPresentTile), nameof(IsAbsentTile), nameof(IsDueTile), nameof(IsAdvanceTile))]
    private StaffTile _tile = StaffTile.None;
    [ObservableProperty] private StaffListItem? _selectedItem;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PanelToggleText))]
    private bool _isPanelOpen;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string _loadError = string.Empty;
    [ObservableProperty] private string _emptyText = string.Empty;

    [ObservableProperty] private string _presentText = "0 / 0";
    [ObservableProperty] private string _absentText = "0";
    [ObservableProperty] private string _salaryDueText = "—";
    [ObservableProperty] private string _salaryDueNote = string.Empty;
    [ObservableProperty] private string _advanceText = "—";
    [ObservableProperty] private string _advanceNote = string.Empty;
    [ObservableProperty] private bool _showDueTile;
    [ObservableProperty] private bool _showAdvanceTile;

    public bool IsPresentTile => Tile == StaffTile.Present;
    public bool IsAbsentTile => Tile == StaffTile.Absent;
    public bool IsDueTile => Tile == StaffTile.SalaryDue;
    public bool IsAdvanceTile => Tile == StaffTile.Advance;
    public string PanelToggleText => IsPanelOpen ? "Hide details" : "Show details";

    private StaffRights Rights => _runner.Rights;

    public event Action? Changed;
    /// <summary>The pending final salary should be opened on the Salary tab.</summary>
    public event Action<DateTime?>? SalaryRequested;

    public StaffOverviewTabViewModel(IStaffOverviewService overview, StaffActionRunner runner,
        StaffPersonPanelViewModel panel, IAuthService auth, ITabularExportService exporter,
        StaffScreenPreferences preferences)
    {
        _overview = overview;
        _runner = runner;
        _auth = auth;
        _exporter = exporter;
        _preferences = preferences;
        Panel = panel;
        _status = StatusOptions[0];
        _isPanelOpen = !preferences.PanelHidden;
        _runner.SalaryRequested += month => SalaryRequested?.Invoke(month);
        Panel.AttendanceChanged += SavedAsync;
    }

    // Company users see every store, so the row says which one a person belongs to.
    private bool ShowStore => string.IsNullOrEmpty(_auth.CurrentUser?.StoreId) && _filter.StoreId == null;

    public Task ShowAsync(StaffHubFilter filter)
    {
        var sameStore = _loaded && filter.StoreId == _filter.StoreId;
        _filter = filter;
        if (!sameStore) return LoadAsync();
        Arrange();
        return Task.CompletedTask;
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    public Task RefreshAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        var version = ++_loadVersion;
        IsLoading = true;
        try
        {
            var overview = await _overview.GetAsync(_filter.StoreId, Status.Value);
            if (version != _loadVersion) return;
            LoadError = string.Empty;
            _loaded = true;
            Apply(overview);
        }
        catch (Exception ex)
        {
            if (version != _loadVersion) return;
            LoadError = $"Could not load the staff: {ex.Message}";
            _loaded = false;
            Apply(new StaffOverview());
        }
        finally
        {
            if (version == _loadVersion) IsLoading = false;
        }
    }

    private void Apply(StaffOverview overview)
    {
        _items = overview.Rows.Select(r => new StaffListItem(r, Rights, ShowStore)).ToList();
        RebuildRoles();
        UpdateTiles(overview);
        Arrange();
    }

    private void RebuildRoles()
    {
        var keep = Role?.Value ?? AllRoles;
        var roles = _items.Select(i => i.Staff.Role).Distinct().OrderBy(StaffEnums.RoleLabel).ToList();
        _arranging = true;
        RoleOptions.Clear();
        RoleOptions.Add(new StaffEnums.Option { Value = AllRoles, Label = "All roles" });
        foreach (var role in roles) RoleOptions.Add(new StaffEnums.Option { Value = role, Label = StaffEnums.RoleLabel(role) });
        Role = RoleOptions.FirstOrDefault(o => o.Value == keep) ?? RoleOptions[0];
        ShowRoleFilter = roles.Count > 1;
        _arranging = false;
    }

    private void UpdateTiles(StaffOverview overview)
    {
        var today = _items.Where(i => i.Row.Today != null).ToList();
        PresentText = $"{today.Count(i => Matches(i, StaffTile.Present))} / {today.Count}";
        AbsentText = today.Count(i => Matches(i, StaffTile.Absent)).ToString();

        var totals = overview.Totals;
        ShowDueTile = totals.SalaryDue != null;
        SalaryDueText = totals.SalaryDue is { } due ? ExportFormatting.FormatInr(due) : "—";
        SalaryDueNote = People(totals.SalaryDueCount ?? 0);
        ShowAdvanceTile = totals.Advance != null;
        AdvanceText = totals.Advance is { } advance ? ExportFormatting.FormatInr(advance) : "—";
        AdvanceNote = People(totals.AdvanceCount ?? 0);
    }

    private static string People(int count) => count == 1 ? "1 person" : $"{count} people";

    private static bool Matches(StaffListItem item, StaffTile tile) => tile switch
    {
        StaffTile.Present => item.State is AttendanceBoardRow.CheckedIn or AttendanceBoardRow.CheckedOut,
        StaffTile.Absent => item.State == AttendanceBoardRow.MarkedAbsent,
        StaffTile.SalaryDue => StaffActionRules.OwesSalary(item.Row),
        StaffTile.Advance => StaffActionRules.HasAdvance(item.Row),
        _ => true,
    };

    private bool MatchesSearch(StaffListItem item)
    {
        var term = _filter.Search.Trim();
        return term.Length == 0
            || new[] { item.Staff.Name, item.Staff.StaffCode, item.Staff.Mobile, item.Staff.RoleLabel, item.Staff.StoreRef?.Name }
                .Any(v => v?.Contains(term, StringComparison.OrdinalIgnoreCase) == true);
    }

    // Filters the loaded people and keeps the selected person selected.
    private void Arrange()
    {
        var keep = SelectedItem?.Id;
        var role = Role?.Value ?? AllRoles;
        _arranging = true;
        Rows.Clear();
        foreach (var item in _items.Where(i =>
                     Matches(i, Tile) && MatchesSearch(i) && (role == AllRoles || i.Staff.Role == role)))
            Rows.Add(item);
        SelectedItem = Rows.FirstOrDefault(i => i.Id == keep) ?? Rows.FirstOrDefault();
        _arranging = false;

        EmptyText = Rows.Count > 0 || IsLoading && !_loaded || LoadError.Length > 0 ? string.Empty
            : _items.Count > 0 ? "Nobody matches these filters."
            : "No staff yet. Use + Add Staff to add the first person.";
        _ = ShowSelectedAsync();
    }

    private Task ShowSelectedAsync() => Panel.ShowAsync(IsPanelOpen ? SelectedItem : null);

    partial void OnSelectedItemChanged(StaffListItem? value)
    {
        if (!_arranging) _ = ShowSelectedAsync();
    }

    partial void OnStatusChanged(StaffEnums.Option value)
    {
        if (_loaded || LoadError.Length > 0) _ = LoadAsync();
    }

    partial void OnRoleChanged(StaffEnums.Option? value)
    {
        if (!_arranging) Arrange();
    }

    partial void OnTileChanged(StaffTile value) => Arrange();

    /// <summary>A tile filters the table; clicking it again shows everyone.</summary>
    [RelayCommand]
    private void ToggleTile(StaffTile tile) => Tile = Tile == tile ? StaffTile.None : tile;

    [RelayCommand]
    private void TogglePanel()
    {
        IsPanelOpen = !IsPanelOpen;
        _preferences.PanelHidden = !IsPanelOpen;
        _ = ShowSelectedAsync();
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task RunActionAsync(StaffActionItem? action)
    {
        if (action == null || _items.FirstOrDefault(i => i.Id == action.StaffId) is not { } item) return;
        if (await _runner.RunAsync(action.Action, item.Row)) await SavedAsync();
    }

    private async Task SavedAsync()
    {
        await LoadAsync();
        Changed?.Invoke();
    }

    // ── Export (Excel / PDF): the people shown ─────────────────────
    public bool CanExport => Rights.Permissions.CanExport(AppModules.Staff);

    public string ExportTitle => "Staff Directory";

    public IReadOnlyList<ExportColumn> ExportColumns { get; } = ExportColumnBuilder.For<StaffListItem>()
        .Text("Code", i => i.Staff.StaffCode)
        .Text("Name", i => i.Name)
        .Text("Role", i => i.Staff.RoleLabel)
        .Text("Store", i => i.Staff.StoreRef?.Name ?? "Central")
        .Text("Mobile", i => i.Staff.Mobile)
        .Text("Email", i => i.Staff.Email)
        .Text("Pay Type", i => i.Staff.SalaryFrequency)
        .Currency("Salary", i => i.Staff.SalaryAmount, ExportTotal.Sum)
        .Currency("Daily Rate", i => i.Staff.DailyRate)
        .Currency("Advance", i => i.Row.Advance ?? 0, ExportTotal.Sum)
        .Currency("Salary Due", i => i.Row.SalaryDue?.Amount ?? 0, ExportTotal.Sum)
        .Text("Status", i => i.Staff.EmploymentLabel)
        .Build();

    private List<StaffListItem> _exportRows = new();

    public void BeginExport() => _exportRows = Rows.ToList();

    public IReadOnlyList<(string, string)> ExportFilterSummary()
    {
        var list = new List<(string, string)> { ("Status", Status.Label) };
        if (Role?.Value is { Length: > 0 }) list.Add(("Role", Role.Label));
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
