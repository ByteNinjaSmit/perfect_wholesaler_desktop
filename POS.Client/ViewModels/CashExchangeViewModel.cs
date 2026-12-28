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

namespace POS.Client.ViewModels;

/// <summary>
/// Cash ↔ Online Exchanges — totals, log, new exchange and cancel.
///   Super admin -> store filter (All + each store).
///   Store user  -> pinned to own store.
/// </summary>
public partial class CashExchangeViewModel : BaseViewModel, IExportableList
{
    private const string Title = "Cash ↔ Online";

    private readonly ICashExchangeService _exchanges;
    private readonly IStoreService _storeService;
    private readonly IPermissionService _permissions;
    private readonly ITabularExportService _exporter;
    private readonly Debouncer _searchPause = new(ListFilterConstants.SearchPause);
    private int _summaryRequest;
    private bool _initialized;
    private CashExchangeQuery? _exportQuery;

    public CashExchangeViewModel(
        ICashExchangeService exchanges,
        IStoreService storeService,
        IAuthService authService,
        IPermissionService permissions,
        ITabularExportService exporter)
    {
        _exchanges = exchanges;
        _storeService = storeService;
        _permissions = permissions;
        _exporter = exporter;
        Scope = new StoreScopeState(storeService, authService);
        Scope.StoreChanged += (_, _) => FilterChanged();
        List = new PagedListState<CashExchange>((page, limit) => _exchanges.ListAsync(Query(), page, limit));
        _dateFrom = _dateTo = IstDateTime.Today;
        _selectedDirectionFilter = DirectionFilters[0];
        _selectedStatusFilter = StatusFilters[0];
    }

    public StoreScopeState Scope { get; }
    public PagedListState<CashExchange> List { get; }
    public IReadOnlyList<CashEnums.Option> DirectionFilters => CashEnums.ExchangeDirectionFilterOptions;
    public IReadOnlyList<CashEnums.Option> StatusFilters => CashEnums.ExchangeStatusFilterOptions;

    [ObservableProperty] private DateTime? _dateFrom;
    [ObservableProperty] private DateTime? _dateTo;
    [ObservableProperty] private CashEnums.Option _selectedDirectionFilter;
    [ObservableProperty] private CashEnums.Option _selectedStatusFilter;
    [ObservableProperty] private string _searchText = string.Empty;
    /// <summary>Totals of the filtered period; null while loading or after a failure (cards show a dash).</summary>
    [ObservableProperty] private CashExchangeSummary? _summary;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasSummaryError))] private string _summaryError = string.Empty;

    public bool HasSummaryError => SummaryError.Length > 0;
    public bool CanCreate => _permissions.CanCreate(AppModules.CashExchanges);
    public bool CanCancel => _permissions.CanUpdate(AppModules.CashExchanges);

    /// <summary>Set by the view: shows the new exchange window; true when an exchange was saved.</summary>
    public Func<ExchangeFormViewModel, bool>? ShowForm { get; set; }

    /// <summary>Set by the view: asks for the cancel reason; null when the user backs out.</summary>
    public Func<CashExchange, string?>? AskCancelReason { get; set; }

    public Func<string, string, bool> Confirm { get; set; } = DialogService.Confirm;
    public Action<string, string> ShowWarning { get; set; } = DialogService.Warning;

    /// <summary>Raised so the view can show the read-only details window.</summary>
    public event Action<RecordDetails>? DetailsRequested;

    [RelayCommand]
    public async Task InitAsync()
    {
        await Scope.InitAsync();
        _initialized = true;
        await ReloadAsync();
    }

    private Task ReloadAsync() => Task.WhenAll(List.ReloadAsync(), LoadSummaryAsync());

    private void FilterChanged()
    {
        if (!_initialized) return;
        _searchPause.Cancel();
        List.ResetPage();
        _ = ReloadAsync();
    }

    partial void OnDateFromChanged(DateTime? value) => FilterChanged();
    partial void OnDateToChanged(DateTime? value) => FilterChanged();
    partial void OnSelectedDirectionFilterChanged(CashEnums.Option value) => FilterChanged();
    partial void OnSelectedStatusFilterChanged(CashEnums.Option value) => FilterChanged();

    partial void OnSearchTextChanged(string value) => _ = _searchPause.RunAsync(() =>
    {
        FilterChanged();
        return Task.CompletedTask;
    });

    [RelayCommand]
    private void SearchNow() => FilterChanged();

    [RelayCommand]
    public Task RefreshAsync() => ReloadAsync();

    private async Task LoadSummaryAsync()
    {
        var request = ++_summaryRequest;
        Summary = null;
        SummaryError = string.Empty;
        try
        {
            var (from, to) = QueryDate.Range(DateFrom, DateTo);
            var summary = await _exchanges.GetSummaryAsync(Scope.StoreId, from, to);
            if (request == _summaryRequest) Summary = summary;
        }
        catch (Exception ex)
        {
            if (request == _summaryRequest) SummaryError = $"Totals could not be loaded: {ex.Message}";
        }
    }

    private CashExchangeQuery Query()
    {
        var (from, to) = QueryDate.Range(DateFrom, DateTo);
        var search = SearchText.Trim();
        return new CashExchangeQuery(Scope.StoreId, SelectedDirectionFilter.Value, SelectedStatusFilter.Value,
            search.Length == 0 ? null : search, from, to);
    }

    [RelayCommand]
    private async Task NewExchangeAsync()
    {
        if (!CanCreate) { ShowWarning("You don't have permission.", "Access Denied"); return; }
        if (ShowForm == null) return;
        var form = new ExchangeFormViewModel(_exchanges, _storeService, Scope.IsSuperAdmin, Scope.StoreId, Scope.ScopeLabel);
        if (ShowForm(form)) await ReloadAsync();
    }

    [RelayCommand]
    private Task CancelExchangeAsync(CashExchange? exchange) => RunExclusiveAsync(async () =>
    {
        if (exchange == null || exchange.IsCancelled || AskCancelReason == null) return;
        if (!CanCancel) { ShowWarning("You don't have permission.", "Access Denied"); return; }

        var reason = AskCancelReason(exchange)?.Trim();
        if (reason == null) return;
        if (reason.Length < PaymentCorrectionConstants.ReasonMinLength
            || reason.Length > PaymentCorrectionConstants.ReasonMaxLength)
        {
            ShowWarning($"The reason must be {PaymentCorrectionConstants.ReasonMinLength} to " +
                        $"{PaymentCorrectionConstants.ReasonMaxLength} characters.", Title);
            return;
        }
        if (!Confirm($"Cancel this {exchange.DirectionLabel} exchange of ₹{exchange.Amount:N2}?\n\n" +
                     "Both the cash and the online account are reversed.", Title)) return;

        IsBusy = true;
        StatusMessage = "Cancelling…";
        try { await _exchanges.CancelAsync(exchange.Id, reason); }
        catch (Exception ex) { SetError(ex.Message); }
        finally { IsBusy = false; }
        // Also after a failure: the row may have been cancelled by someone else.
        await ReloadAsync();
    });

    [RelayCommand]
    private void ViewExchange(CashExchange? exchange)
    {
        if (exchange != null) DetailsRequested?.Invoke(RecordDetailsBuilder.ForExchange(exchange));
    }

    // ── Export (Excel / PDF) ───────────────────────────────────────────
    public bool CanExport => _permissions.CanExport(AppModules.CashExchanges);

    public string ExportTitle => "Cash Exchanges";

    public IReadOnlyList<ExportColumn> ExportColumns { get; } = ExportColumnBuilder.For<CashExchange>()
        .Text("Date", e => e.ExchangeDateDisplay)
        .Text("Store", e => e.StoreName)
        .Text("Direction", e => e.DirectionLabel)
        // A cancelled exchange moved no money, so it adds nothing to the total.
        .Currency("Amount", e => e.IsCancelled ? 0m : e.Amount, ExportTotal.Sum)
        .Text("Cash Account", e => e.CashAccountName)
        .Text("Online Account", e => e.OnlineAccountName)
        .Text("Party", e => e.PartyDisplay)
        .Text("Online Mode", e => e.OnlineModeLabel)
        .Text("Online Ref", e => e.OnlineRef)
        .Text("Notes", e => e.Notes)
        .Text("Status", e => e.StatusLabel)
        .Text("By", e => e.CreatedByName)
        .Build();

    public string? ExportScope => Scope.Name;

    public (DateTime From, DateTime To)? ExportPeriod =>
        DateFrom is { } from && DateTo is { } to ? (from, to) : null;

    /// <summary>Freezes the filters so a change during the export cannot alter the result.</summary>
    public void BeginExport() => _exportQuery = Query();

    public IReadOnlyList<(string, string)> ExportFilterSummary()
    {
        var list = new List<(string, string)> { ("Store", Scope.Name) };
        if (DateFrom != null || DateTo != null)
            list.Add(("Period", $"{DateFrom:dd-MMM-yyyy} to {DateTo:dd-MMM-yyyy}"));
        if (SelectedDirectionFilter.Value != null) list.Add(("Direction", SelectedDirectionFilter.Label));
        if (SelectedStatusFilter.Value != null) list.Add(("Status", SelectedStatusFilter.Label));
        if (!string.IsNullOrWhiteSpace(SearchText)) list.Add(("Search", SearchText.Trim()));
        return list;
    }

    public async Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        var result = await _exchanges.ListAsync(_exportQuery ?? Query(), page, pageSize);
        return new ExportPage(result.Items.Cast<object>().ToList(), result.TotalCount);
    }

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
