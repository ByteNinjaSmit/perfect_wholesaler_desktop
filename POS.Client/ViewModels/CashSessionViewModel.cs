using System.Collections.ObjectModel;
using System.Windows.Threading;
using POS.Client.DTOs;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;
using POS.Client.ViewModels.Sessions;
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

    private bool _initialized;
    private int _activeRequest;

    [ObservableProperty] private bool _isSuperAdmin;
    [ObservableProperty] private string _scopeLabel = string.Empty;
    [ObservableProperty] private Store? _selectedStore;
    [ObservableProperty] private CashEnums.Option? _selectedStatusFilter;

    [ObservableProperty] private CashSession? _activeSession;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ShowNoSession))] private bool _hasActiveSession;

    // The open-session card: live figures and what is wrong, if anything.
    [ObservableProperty] private IReadOnlyList<FigureItem> _activeFigures = Array.Empty<FigureItem>();
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasFiguresError))] private string _figuresError = string.Empty;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasActiveError), nameof(ShowNoSession))]
    private string _activeError = string.Empty;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasStaleWarning))] private string _staleWarning = string.Empty;

    public bool HasFiguresError => FiguresError.Length > 0;
    public bool HasActiveError => ActiveError.Length > 0;
    public bool HasStaleWarning => StaleWarning.Length > 0;
    public bool ShowNoSession => !HasActiveSession && !HasActiveError;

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

    public ObservableCollection<Store> Stores { get; } = new();
    /// <summary>Past and open sessions, newest first, with paging and load state.</summary>
    public PagedListState<CashSession> List { get; }
    public string SessionNoun => List.TotalCount == 1 ? "session" : "sessions";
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
        List = new PagedListState<CashSession>(FetchSessionsAsync);
        List.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(List.TotalCount)) OnPropertyChanged(nameof(SessionNoun));
        };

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
        List.ResetPage();
        _ = ReloadAsync();
    }

    partial void OnSelectedStatusFilterChanged(CashEnums.Option? value)
    {
        if (!_initialized) return;
        List.ResetPage();
        _ = List.ReloadAsync();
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
        await Task.WhenAll(LoadActiveAsync(), LoadTodayAsync(), List.ReloadAsync());
    }

    private async Task LoadActiveAsync()
    {
        // A reply for a store that is no longer selected is dropped.
        var request = ++_activeRequest;
        ActiveError = string.Empty;
        if (IsAllStores) { ShowActive(null, null, string.Empty); return; }

        CashSession? active;
        try { active = await _sessions.GetActiveAsync(ScopedStoreId()); }
        catch (Exception ex)
        {
            if (request != _activeRequest) return;
            ShowActive(null, null, string.Empty);
            ActiveError = $"Could not check for an open session: {ex.Message}";
            return;
        }

        SessionPreview? preview = null;
        var problem = string.Empty;
        if (active != null)
        {
            try { preview = await _sessions.PreviewAsync(active.Id); }
            catch (Exception ex) { problem = $"The live figures could not be read: {ex.Message}"; }
        }
        if (request != _activeRequest) return;
        ShowActive(active, preview, problem);
    }

    private void ShowActive(CashSession? active, SessionPreview? preview, string problem)
    {
        ActiveSession = active;
        HasActiveSession = active != null;
        ActiveFigures = active == null ? Array.Empty<FigureItem>() : SessionFigures.Open(active, preview).Items();
        FiguresError = problem;
        StaleWarning = active != null && IsFromEarlierDay(active)
            ? $"This session was opened on {active.OpenedAtDisplay} and is still open. " +
              "Close it, then open today's session."
            : string.Empty;
        RecomputeCloseGate();
    }

    private static bool IsFromEarlierDay(CashSession session) =>
        CashSessionGate.Evaluate(session, session.StoreName).Status == CashSessionGate.GateStatus.StaleSession;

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

    private async Task<PagedResponse<CashSession>> FetchSessionsAsync(int page, int pageSize)
    {
        var result = await _sessions.ListAsync(
            storeId: IsAllStores ? null : ScopedStoreId(),
            status: SelectedStatusFilter?.Value,
            page: page,
            limit: pageSize);
        await FillFromPreviewAsync(result.Items);
        return result;
    }

    // Only for a server whose list sends no cashIn: there Expected is 0 for an open session, so the live
    // figures come from its preview. A figure that cannot be read is marked, never left at zero.
    private Task FillFromPreviewAsync(IEnumerable<CashSession> rows) =>
        Task.WhenAll(rows.Where(s => s.IsOpen && s.CashIn == null && !s.ExpectedUnavailable).Select(FillAsync));

    private async Task FillAsync(CashSession session)
    {
        try
        {
            var preview = await _sessions.PreviewAsync(session.Id);
            if (preview != null)
            {
                session.ExpectedClosingCash = preview.ExpectedClosingCash;
                session.CashIn = preview.Movements?.TotalIn;
                session.CashOut = preview.Movements?.TotalOut;
                return;
            }
        }
        catch { /* marked below; the grid shows "Not available" */ }
        session.ExpectedUnavailable = true;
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
        var dlg = new CloseSessionWindow(_sessions, _cashBank, _permissions, _exporter, ActiveSession.Id,
            ActiveSession.StoreName)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        if (dlg.ShowDialog() == true) await ReloadAsync();
    }

    [RelayCommand]
    private void ViewSession(CashSession? session)
    {
        if (session == null) return;
        var detail = new SessionDetailViewModel(_sessions, _permissions, _exporter, session.Id, session.StoreName);
        new SessionDetailWindow(detail) { Owner = System.Windows.Application.Current.MainWindow }.ShowDialog();
    }

    [RelayCommand]
    private void ShowMoneyFlow() => ViewSession(ActiveSession);
}
