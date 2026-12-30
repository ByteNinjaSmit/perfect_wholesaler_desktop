using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;

namespace POS.Client.ViewModels.Sessions;

public enum SessionTab { Flow, Checks, Notes }

/// <summary>
/// The window of one cash session: money flow, checks and the note counts. A failed load shows its error with
/// Retry, never zeros. A server without the flow endpoint still gives the figures, with a notice instead of lines.
/// </summary>
public partial class SessionDetailViewModel : ObservableObject, IExportableList
{
    public const string NeedsServerUpdateMessage =
        "The money flow needs the server update. The figures above are correct; the list of money movements and " +
        "the checks will appear once the server is updated.";
    public const string NoLinesMessage =
        "This older session is not linked to a cash account, so its money movements cannot be listed. " +
        "The figures above come from what was stored when it was closed.";
    private const string CentralName = "All / Central";

    private readonly ICashSessionService _sessions;
    private readonly IPermissionService _permissions;
    private readonly ITabularExportService _exporter;
    private readonly string _sessionId;
    private readonly string? _knownStoreName;

    public SessionDetailViewModel(ICashSessionService sessions, IPermissionService permissions,
        ITabularExportService exporter, string sessionId, string? knownStoreName = null)
    {
        _sessions = sessions;
        _permissions = permissions;
        _exporter = exporter;
        _sessionId = sessionId;
        _knownStoreName = knownStoreName;
    }

    // ── Load state (ListStateOverlay) ───────────────────────────────────
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasError))] private string _errorMessage = string.Empty;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CanExport))] private bool _hasData;
    public bool HasError => ErrorMessage.Length > 0;
    public bool IsEmpty => false;

    // ── Header ──────────────────────────────────────────────────────────
    [ObservableProperty] private string _headerText = "Cash session";
    [ObservableProperty] private string _subText = string.Empty;
    [ObservableProperty] private string _accountText = string.Empty;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasNotes))] private string _notes = string.Empty;
    public bool HasNotes => Notes.Length > 0;
    public string StoreName { get; private set; } = string.Empty;
    private CashSession _session = new();

    // ── Figures ─────────────────────────────────────────────────────────
    [ObservableProperty] private IReadOnlyList<FigureItem> _figures = Array.Empty<FigureItem>();

    // ── Tabs ────────────────────────────────────────────────────────────
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFlowTab), nameof(IsChecksTab), nameof(IsNotesTab))]
    private SessionTab _selectedTab = SessionTab.Flow;

    public bool IsFlowTab { get => SelectedTab == SessionTab.Flow; set => Select(SessionTab.Flow, value); }
    public bool IsChecksTab { get => SelectedTab == SessionTab.Checks; set => Select(SessionTab.Checks, value); }
    public bool IsNotesTab { get => SelectedTab == SessionTab.Notes; set => Select(SessionTab.Notes, value); }

    private void Select(SessionTab tab, bool chosen)
    {
        if (chosen) SelectedTab = tab;
    }

    // ── Checks ──────────────────────────────────────────────────────────
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WarningCount), nameof(HasWarnings), nameof(ChecksHeader), nameof(WarningSummary))]
    private IReadOnlyList<CheckRow> _checks = Array.Empty<CheckRow>();
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasChecksNotice))] private string _checksNotice = string.Empty;

    public int WarningCount => Checks.Count(c => c.IsWarning);
    public bool HasWarnings => WarningCount > 0;
    public bool HasChecksNotice => ChecksNotice.Length > 0;
    public string ChecksHeader => HasWarnings ? $"Checks ({WarningCount})" : "Checks";
    // The server's title is the same for ok and warn (it names the check); the detail states the problem.
    public string WarningSummary => string.Join("\n",
        Checks.Where(c => c.IsWarning).Select(c => c.HasDetail ? c.Detail : c.Title));

    // ── Note counts ─────────────────────────────────────────────────────
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasOpeningCount))] private Denomination? _openingCount;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasClosingCount))] private Denomination? _closingCount;
    [ObservableProperty] private string _closingCountNote = string.Empty;
    public bool HasOpeningCount => OpeningCount != null;
    public bool HasClosingCount => ClosingCount != null;

    [RelayCommand]
    private void ShowChecks() => SelectedTab = SessionTab.Checks;

    [RelayCommand]
    private Task RetryAsync() => LoadAsync();

    public async Task LoadAsync()
    {
        if (IsLoading) return;
        IsLoading = true;
        ErrorMessage = string.Empty;
        HasData = false;
        try
        {
            try { Show(await _sessions.GetFlowAsync(_sessionId)); }
            catch (ApiException ex) when (IsMissingEndpoint(ex)) { await ShowWithoutFlowAsync(); }
            HasData = true;
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        finally { IsLoading = false; }
    }

    // An old server has no such route; a new one says which session it did not find.
    private static bool IsMissingEndpoint(ApiException ex) =>
        ex.StatusCode == HttpStatusCode.NotFound && ex.Code != CashEnums.SessionNotFoundCode;

    private void Show(CashSessionFlow flow)
    {
        var session = flow.Session ?? throw new InvalidOperationException("The server sent no session.");
        ShowHeader(session, flow.LinkedAccount?.Name);
        Figures = SessionFigures.FromTotals(flow.Totals, session.IsOpen).Items();
        Checks = flow.Checks.Select(c => new CheckRow(c)).ToList();
        ChecksNotice = string.Empty;
        ShowFlow(flow);
    }

    private async Task ShowWithoutFlowAsync()
    {
        var session = await _sessions.GetByIdAsync(_sessionId)
                      ?? throw new InvalidOperationException("The cash session was not found.");
        SessionFigures figures;
        string? account = session.LinkedAccount?.Name;
        if (session.IsOpen)
        {
            var preview = await _sessions.PreviewAsync(_sessionId)
                          ?? throw new InvalidOperationException("The figures of this session could not be read.");
            figures = SessionFigures.Open(session, preview);
            account = preview.LinkedAccount?.Name ?? account;
        }
        else
        {
            figures = SessionFigures.Closed(session);
        }

        ShowHeader(session, account);
        Figures = figures.Items();
        Checks = Array.Empty<CheckRow>();
        ChecksNotice = NeedsServerUpdateMessage;
        ShowNoFlow(NeedsServerUpdateMessage);
    }

    private void ShowHeader(CashSession session, string? accountName)
    {
        _session = session;
        StoreName = !string.IsNullOrWhiteSpace(session.Store?.Name) ? session.Store.Name
            : !string.IsNullOrWhiteSpace(_knownStoreName) ? _knownStoreName
            : session.Store == null ? CentralName : string.Empty;

        HeaderText = string.Join("  •  ",
            new[] { StoreName, session.SessionDateDisplay, session.StatusLabel }.Where(t => t.Length > 0));
        var opened = $"Opened {session.OpenedAtDisplay} by {session.OpenedByName}";
        SubText = session.IsOpen
            ? opened
            : $"{opened}   |   Closed {session.ClosedAtDisplay} by {session.ClosedByName}";
        AccountText = string.IsNullOrWhiteSpace(accountName) ? string.Empty : $"Reconciled with: {accountName}";
        Notes = session.Notes ?? string.Empty;

        OpeningCount = session.OpeningDenomination;
        ClosingCount = session.IsOpen ? null : session.ClosingDenomination;
        ClosingCountNote = session.IsOpen ? "The session is still open: the drawer is not counted yet."
            : ClosingCount == null ? "No closing count was recorded." : string.Empty;
    }
}
