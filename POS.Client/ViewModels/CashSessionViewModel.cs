using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;
using POS.Client.Views.Cash;

namespace POS.Client.ViewModels;

/// <summary>
/// Cash Tally — daily cash register sessions. Open with opening denomination,
/// close with counted denomination measured against system-expected cash.
///   Super admin -> store picker (each store + Central).
///   Store user  -> pinned to own store.
/// </summary>
public partial class CashSessionViewModel : BaseViewModel, IExportableList
{
    private readonly ICashSessionService _sessions;
    private readonly ICashBankService _cashBank;
    private readonly IStoreService _storeService;
    private readonly IAuthService _authService;
    private readonly IPermissionService _permissions;
    private readonly ITabularExportService _exporter;

    private const int PageSize = 20;
    private bool _initialized;

    [ObservableProperty] private bool _isSuperAdmin;
    [ObservableProperty] private string _scopeLabel = string.Empty;
    [ObservableProperty] private Store? _selectedStore;
    [ObservableProperty] private CashEnums.Option? _selectedStatusFilter;

    [ObservableProperty] private CashSession? _activeSession;
    [ObservableProperty] private bool _hasActiveSession;

    // Today's (IST) session, open or closed — drives the "one session per day"
    // rule: once today's session is closed, Open Session stays locked until
    // the next calendar day (mirrors the server guard).
    [ObservableProperty] private CashSession? _todaySession;
    [ObservableProperty] private bool _dayExhausted;
    public string DayExhaustedMessage =>
        TodaySession == null ? string.Empty
        : $"Today's cash session ({TodaySession.SessionDateDisplay}) is already closed. " +
          "A new session can only be opened tomorrow.";

    // Close-gate state (7:00 PM IST rule for store users; super admin bypasses).
    [ObservableProperty] private bool _canCloseNow = true;
    [ObservableProperty] private bool _showCloseBlockedNote;
    public string CloseBlockedMessage => CashEnums.SessionCloseBeforeCutoffMessage;

    // Re-evaluates the close gate every minute so the button unlocks at the cutoff
    // without a manual refresh. Only runs while a session is waiting for the cutoff.
    private readonly DispatcherTimer _closeGateTimer;

    [ObservableProperty] private int _currentPage = 1;
    [ObservableProperty] private int _totalPages = 1;
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private bool _hasNextPage;
    [ObservableProperty] private bool _hasPrevPage;
    [ObservableProperty] private bool _isEmpty;

    public ObservableCollection<Store> Stores { get; } = new();
    public ObservableCollection<CashSession> Sessions { get; } = new();
    public IReadOnlyList<CashEnums.Option> StatusFilters => CashEnums.SessionStatusFilterOptions;

    public bool CanCreate => _permissions.CanCreate(AppModules.CashSessions);
    public bool CanUpdate => _permissions.CanUpdate(AppModules.CashSessions);

    public CashSessionViewModel(
        ICashSessionService sessions,
        ICashBankService cashBank,
        IStoreService storeService,
        IAuthService authService,
        IPermissionService permissions,
        ITabularExportService exporter)
    {
        _sessions = sessions;
        _cashBank = cashBank;
        _storeService = storeService;
        _authService = authService;
        _permissions = permissions;
        _exporter = exporter;
        _selectedStatusFilter = StatusFilters[0];

        _closeGateTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
        _closeGateTimer.Tick += (_, _) => RecomputeCloseGate();
    }

    // Applies the time-of-day close rule to the current active session.
    private void RecomputeCloseGate()
    {
        var allowed = ActiveSession == null
            || CashSessionPolicy.CanCloseNow(ActiveSession.OpenedAt, IsSuperAdmin);
        CanCloseNow = allowed;
        ShowCloseBlockedNote = HasActiveSession && !allowed;

        // Tick only while a store user is waiting for the cutoff; stop otherwise.
        if (ShowCloseBlockedNote) _closeGateTimer.Start();
        else _closeGateTimer.Stop();
    }

    [RelayCommand]
    public async Task InitAsync()
    {
        if (_initialized) { await ReloadAsync(); return; }

        var user = _authService.CurrentUser;
        IsSuperAdmin = user != null && string.IsNullOrEmpty(user.StoreId);

        if (IsSuperAdmin)
        {
            Stores.Clear();
            try
            {
                foreach (var s in await _storeService.GetAllAsync()) Stores.Add(s);
            }
            catch (Exception ex) { SetError($"Failed to load stores: {ex.Message}"); }
            Stores.Add(new Store { Id = string.Empty, Name = "Central (No Store)" });
            // Read-only overview of every store's sessions (B-39). Opening/closing needs a specific store.
            Stores.Add(new Store { Id = AllStoresId, Name = "All Stores" });
            SelectedStore = Stores.Count > 0 ? Stores[0] : null;
        }
        else
        {
            ScopeLabel = string.IsNullOrWhiteSpace(user?.StoreName) ? "My Store" : user!.StoreName!;
        }

        _initialized = true;
        await ReloadAsync();
    }

    partial void OnSelectedStoreChanged(Store? value)
    {
        if (!_initialized) return;
        CurrentPage = 1;
        _ = ReloadAsync();
    }

    partial void OnSelectedStatusFilterChanged(CashEnums.Option? value)
    {
        if (!_initialized) return;
        CurrentPage = 1;
        _ = LoadHistoryAsync();
    }

    private const string AllStoresId = "*";
    private bool IsAllStores => IsSuperAdmin && SelectedStore?.Id == AllStoresId;

    // null when the super-admin picks "Central"; own store for store users.
    private string? ScopedStoreId()
    {
        if (!IsSuperAdmin) return _authService.CurrentUser?.StoreId;
        return string.IsNullOrEmpty(SelectedStore?.Id) ? "null" : SelectedStore!.Id;
    }

    [RelayCommand]
    public Task RefreshAsync() => ReloadAsync();

    private async Task ReloadAsync()
    {
        await Task.WhenAll(LoadActiveAsync(), LoadTodayAsync(), LoadHistoryAsync());
    }

    private async Task LoadActiveAsync()
    {
        try
        {
            if (IsAllStores) { ActiveSession = null; HasActiveSession = false; RecomputeCloseGate(); return; }
            ActiveSession = await _sessions.GetActiveAsync(ScopedStoreId());
            HasActiveSession = ActiveSession != null;
            RecomputeCloseGate();
        }
        catch (Exception ex) { SetError($"Failed to load active session: {ex.Message}"); }
    }

    // One session per calendar day: if today already has a session and it's
    // closed, Open Session stays locked until tomorrow — the open one (if any)
    // is already surfaced via ActiveSession/HasActiveSession.
    private async Task LoadTodayAsync()
    {
        try
        {
            if (IsAllStores) { TodaySession = null; DayExhausted = false; return; }
            TodaySession = await _sessions.GetTodayAsync(ScopedStoreId());
            DayExhausted = TodaySession != null && !TodaySession.IsOpen;
        }
        catch (Exception ex) { SetError($"Failed to load today's session: {ex.Message}"); }
    }

    private async Task LoadHistoryAsync()
    {
        SetBusy(true, "Loading sessions…");
        try
        {
            var result = await _sessions.ListAsync(
                storeId: IsAllStores ? null : ScopedStoreId(),
                status: SelectedStatusFilter?.Value,
                page: CurrentPage,
                limit: PageSize);

            // The list endpoint leaves Expected at 0 for an open session; take the live book
            // value from the preview endpoint so the grid matches the session detail.
            await Task.WhenAll(result.Items.Where(s => s.IsOpen).Select(FillOpenSessionExpectedAsync));

            Sessions.Clear();
            foreach (var s in result.Items) Sessions.Add(s);
            TotalCount = result.TotalCount;
            TotalPages = Math.Max(1, result.TotalPages);
            HasNextPage = CurrentPage < TotalPages;
            HasPrevPage = CurrentPage > 1;
            IsEmpty = Sessions.Count == 0;
        }
        catch (Exception ex)
        {
            SetError($"Failed to load sessions: {ex.Message}");
            IsEmpty = Sessions.Count == 0;
        }
        finally { SetBusy(false, string.Empty); }
    }

    private async Task FillOpenSessionExpectedAsync(CashSession session)
    {
        try
        {
            var preview = await _sessions.PreviewAsync(session.Id);
            if (preview != null) session.ExpectedClosingCash = preview.ExpectedClosingCash;
        }
        catch { /* keep the list value; the detail window still shows the live preview */ }
    }

    [RelayCommand]
    public async Task NextPageAsync()
    {
        if (!HasNextPage) return;
        CurrentPage++;
        await LoadHistoryAsync();
    }

    [RelayCommand]
    public async Task PrevPageAsync()
    {
        if (!HasPrevPage) return;
        CurrentPage--;
        await LoadHistoryAsync();
    }

    [RelayCommand]
    private async Task OpenSessionAsync()
    {
        if (!CanCreate) { DialogService.Warning("You don't have permission.", "Access Denied"); return; }
        if (IsAllStores)
        {
            DialogService.Warning("Select a specific store (or Central) to open a session.", "Cash Tally");
            return;
        }
        if (HasActiveSession)
        {
            DialogService.Warning("A session is already open for this store. Close it first.", "Cash Tally");
            return;
        }
        if (DayExhausted)
        {
            DialogService.Warning(DayExhaustedMessage, "Cash Tally");
            return;
        }
        var storeId = ScopedStoreId();
        var dlg = new OpenSessionWindow(_sessions, _cashBank, storeId == "null" ? null : storeId)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        if (dlg.ShowDialog() == true) await ReloadAsync();
    }

    [RelayCommand]
    private async Task CloseSessionAsync()
    {
        if (ActiveSession == null) return;
        if (!CanUpdate) { DialogService.Warning("You don't have permission.", "Access Denied"); return; }
        // Enforce the 7:00 PM IST rule for store users; super admin bypasses.
        RecomputeCloseGate();
        if (!CanCloseNow)
        {
            DialogService.Warning(CloseBlockedMessage, "Cash Tally");
            return;
        }
        var dlg = new CloseSessionWindow(_sessions, _cashBank, _permissions, ActiveSession.Id)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        if (dlg.ShowDialog() == true) await ReloadAsync();
    }

    [RelayCommand]
    private void ViewSession(CashSession? session)
    {
        if (session == null) return;
        new SessionDetailWindow(_sessions, session.Id)
        {
            Owner = System.Windows.Application.Current.MainWindow
        }.ShowDialog();
    }

    // ── Export (Excel / PDF) ───────────────────────────────────────────
    public bool CanExport => _permissions.CanExport(AppModules.CashSessions);

    public string ExportTitle => "Cash Tally Sessions";

    public IReadOnlyList<ExportColumn> ExportColumns { get; } = ExportColumnBuilder.For<CashSession>()
        .Text("Date", s => s.SessionDateDisplay)
        .Text("Store", s => s.StoreName)
        .Text("Account", s => s.LinkedAccountName)
        .Text("Status", s => s.StatusLabel)
        .Currency("Opening", s => s.OpeningCash, ExportTotal.Sum)
        .Currency("Expected", s => s.ExpectedClosingCash, ExportTotal.Sum)
        .Currency("Counted", s => s.ActualClosingCash, ExportTotal.Sum)
        .Currency("Difference", s => s.Difference, ExportTotal.Sum)
        .Text("Opened By", s => s.OpenedByName)
        .Text("Closed By", s => s.ClosedByName)
        .Text("Notes", s => s.Notes)
        .Build();

    public IReadOnlyList<(string, string)> ExportFilterSummary()
    {
        var list = new List<(string, string)>();
        if (IsSuperAdmin && SelectedStore != null) list.Add(("Store", SelectedStore.Name));
        else if (!string.IsNullOrEmpty(ScopeLabel)) list.Add(("Store", ScopeLabel));
        if (!string.IsNullOrEmpty(SelectedStatusFilter?.Value)) list.Add(("Status", SelectedStatusFilter.Label));
        return list;
    }

    public async Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        var result = await _sessions.ListAsync(
            storeId: IsAllStores ? null : ScopedStoreId(),
            status: SelectedStatusFilter?.Value,
            page: page,
            limit: pageSize);
        return new ExportPage(result.Items.Cast<object>().ToList(), result.TotalCount);
    }

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
