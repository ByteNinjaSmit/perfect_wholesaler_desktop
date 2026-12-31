using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Staffing;

/// <summary>
/// The one Staff screen: tabs (Staff, Attendance, Salary, Money History) sharing a store picker and a
/// search box. Each tab has its own view model; this one only picks the tab and passes the filter on.
/// </summary>
public partial class StaffHubViewModel : BaseViewModel
{
    public const int StaffIndex = 0;
    public const int AttendanceIndex = 1;
    public const int SalaryIndex = 2;
    public const int MoneyIndex = 3;

    private static readonly string[] TabKeys =
        { StaffHub.StaffTab, StaffHub.AttendanceTab, StaffHub.SalaryTab, StaffHub.MoneyTab };

    private readonly IStaffDialogs _dialogs;
    private readonly IAuthService _auth;
    private readonly IStoreService _storeService;
    private readonly StaffRights _rights;
    private readonly IStaffHubTab[] _tabs;
    // What each tab was last shown with, and which ones another tab's save made out of date.
    private readonly Dictionary<IStaffHubTab, StaffHubFilter> _shown = new();
    private readonly HashSet<IStaffHubTab> _stale = new();
    private bool _ready;

    public StaffOverviewTabViewModel Overview { get; }
    public StaffAttendanceTabViewModel Attendance { get; }
    public StaffSalaryViewModel Salary { get; }
    public StaffMoneyTabViewModel Money { get; }

    public ObservableCollection<Store> Stores { get; } = new();

    [ObservableProperty] private Store? _selectedStore;
    [ObservableProperty] private bool _showStorePicker;
    [ObservableProperty] private string _search = string.Empty;
    [ObservableProperty] private int _selectedTabIndex;

    public bool ShowStaffTab => _rights.Permissions.CanRead(AppModules.Staff);
    public bool ShowAttendanceTab => _rights.ViewAttendance;
    public bool ShowSalaryTab => _rights.ViewSalary || _rights.ViewIncentives;
    public bool ShowMoneyTab => _rights.ViewMoney;
    public bool CanAddStaff => _rights.AddStaff;

    public StaffHubFilter Filter => new(
        string.IsNullOrEmpty(SelectedStore?.Id) ? null : SelectedStore!.Id, Search.Trim());

    /// <summary>True when the user may see at least one tab (the top bar button).</summary>
    public static bool CanOpen(IPermissionService permissions)
    {
        var rights = new StaffRights(permissions);
        return permissions.CanRead(AppModules.Staff) || rights.ViewAttendance || rights.ViewMoney;
    }

    public StaffHubViewModel(IPermissionService permissions, IAuthService auth, IStoreService storeService,
        IStaffDialogs dialogs, StaffOverviewTabViewModel overview, StaffAttendanceTabViewModel attendance,
        StaffSalaryViewModel salary, StaffMoneyTabViewModel money)
    {
        _rights = new StaffRights(permissions);
        _auth = auth;
        _storeService = storeService;
        _dialogs = dialogs;
        Overview = overview;
        Attendance = attendance;
        Salary = salary;
        Money = money;
        _tabs = new IStaffHubTab[] { overview, attendance, salary, money };

        foreach (var tab in _tabs) tab.Changed += () => MarkOthersStale(tab);
        Overview.SalaryRequested += OpenSalary;
        _selectedTabIndex = FirstVisible();
    }

    private bool IsVisible(int index) => index switch
    {
        StaffIndex => ShowStaffTab,
        AttendanceIndex => ShowAttendanceTab,
        SalaryIndex => ShowSalaryTab,
        MoneyIndex => ShowMoneyTab,
        _ => false,
    };

    private int FirstVisible() => Math.Max(0, Enumerable.Range(0, TabKeys.Length).FirstOrDefault(IsVisible));

    /// <summary>Opens the tab a navigation key belongs to (the first visible one when it may not be seen).</summary>
    public void Open(string navKey)
    {
        if (!StaffHub.Routes.TryGetValue(navKey, out var route)) return;
        var index = Array.IndexOf(TabKeys, route.Tab);
        if (!IsVisible(index)) { SelectedTabIndex = FirstVisible(); return; }
        if (route.Incentives && Salary.Incentives.CanView) Salary.SelectedTabIndex = StaffSalaryViewModel.IncentivesTab;
        SelectedTabIndex = index;
    }

    private void OpenSalary(DateTime? month)
    {
        if (!ShowSalaryTab) return;
        if (month is { } m) Salary.ShowMonth(m);
        SelectedTabIndex = SalaryIndex;
    }

    [RelayCommand]
    public async Task InitAsync()
    {
        if (!_ready)
        {
            await LoadStoresAsync();
            _ready = true;
        }
        await ShowCurrentAsync();
    }

    private async Task LoadStoresAsync()
    {
        ShowStorePicker = string.IsNullOrEmpty(_auth.CurrentUser?.StoreId);
        if (!ShowStorePicker) return;
        try
        {
            var stores = await _storeService.GetAllAsync();
            Stores.Clear();
            Stores.Add(new Store { Id = StaffHub.AllStores, Name = "— All Stores —" });
            Stores.Add(new Store { Id = StaffHub.CentralOnly, Name = "— Central (no store) —" });
            foreach (var s in stores) Stores.Add(s);
            SelectedStore = Stores[0];
        }
        catch { ShowStorePicker = false; /* every tab still loads for all stores */ }
    }

    private async Task ShowCurrentAsync()
    {
        if (!_ready || SelectedTabIndex < 0 || !IsVisible(SelectedTabIndex)) return;
        var tab = _tabs[SelectedTabIndex];
        var filter = Filter;
        // A change of store reloads by itself; otherwise a stale tab is told to read again.
        var refresh = _stale.Remove(tab) && _shown.TryGetValue(tab, out var last) && last.StoreId == filter.StoreId;
        _shown[tab] = filter;
        try
        {
            await tab.ShowAsync(filter);
            if (refresh) await tab.RefreshAsync();
        }
        catch (Exception ex) { SetError(ex.Message); }
    }

    partial void OnSelectedTabIndexChanged(int value) => _ = ShowCurrentAsync();
    partial void OnSelectedStoreChanged(Store? value) => _ = ShowCurrentAsync();
    partial void OnSearchChanged(string value) => _ = ShowCurrentAsync();

    private void MarkOthersStale(IStaffHubTab changed)
    {
        foreach (var tab in _tabs.Where(t => t != changed)) _stale.Add(tab);
    }

    /// <summary>F5: reads the open tab again.</summary>
    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (!_ready || !IsVisible(SelectedTabIndex)) return;
        var tab = _tabs[SelectedTabIndex];
        _stale.Remove(tab);
        try { await tab.RefreshAsync(); }
        catch (Exception ex) { SetError(ex.Message); }
    }

    /// <summary>
    /// Enter in the search box on the Attendance tab: marks the one matching person present and clears the
    /// box for the next name or code.
    /// </summary>
    [RelayCommand]
    private async Task SearchEnterAsync()
    {
        if (SelectedTabIndex != AttendanceIndex || Search.Trim().Length == 0) return;
        if (await Attendance.MarkSingleMatchAsync()) Search = string.Empty;
    }

    [RelayCommand]
    private async Task AddStaffAsync()
    {
        if (!CanAddStaff || !_dialogs.StaffForm(null)) return;
        foreach (var tab in _tabs) _stale.Add(tab);
        await RefreshAsync();
    }
}
