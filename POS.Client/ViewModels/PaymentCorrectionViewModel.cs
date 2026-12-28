using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

/// <summary>One pill of the bill type picker.</summary>
public sealed partial class CorrectionTypeChoice : ObservableObject
{
    public CorrectionTypeChoice(CorrectionType type)
    {
        Value = type.Value;
        Label = type.Label;
    }

    public string Value { get; }
    public string Label { get; }
    [ObservableProperty] private bool _isSelected;
}

/// <summary>Change Bill Payments screen: the bills that can be corrected, and the history of changes.</summary>
public partial class PaymentCorrectionViewModel : BaseViewModel
{
    public const int BillsTab = 0;
    public const int HistoryTab = 1;

    private readonly IPaymentCorrectionService _service;
    private readonly Debouncer _searchPause = new(ListFilterConstants.SearchPause);
    private bool _ready;

    public PaymentCorrectionViewModel(IPaymentCorrectionService service, IStoreService stores, IAuthService auth)
    {
        _service = service;
        Scope = new StoreScopeState(stores, auth);
        Scope.StoreChanged += (_, _) => FilterChanged();
        Bills = new PagedListState<CorrectionBill>(FetchBillsAsync);
        History = new PagedListState<CorrectionHistoryRow>(FetchHistoryAsync);
        _dateTo = IstDateTime.Today;
        _dateFrom = _dateTo.Value.AddDays(1 - PaymentCorrectionConstants.DefaultRangeDays);
        _selectedTender = PaymentCorrectionConstants.TenderFilters[0];
    }

    public StoreScopeState Scope { get; }
    public PagedListState<CorrectionBill> Bills { get; }
    public PagedListState<CorrectionHistoryRow> History { get; }
    public ObservableCollection<CorrectionTypeChoice> Types { get; } = new();
    public IReadOnlyList<CashEnums.Option> TenderFilters => PaymentCorrectionConstants.TenderFilters;

    [ObservableProperty] private DateTime? _dateFrom;
    [ObservableProperty] private DateTime? _dateTo;
    [ObservableProperty] private CashEnums.Option _selectedTender;
    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private int _selectedTab;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasTypesError))] private string _typesError = string.Empty;

    public bool HasTypesError => TypesError.Length > 0;
    public bool IsBillsTab => SelectedTab == BillsTab;

    private string? SelectedType => Types.FirstOrDefault(t => t.IsSelected)?.Value;

    /// <summary>Set by the view: shows the change window and returns true when the lists must be re-read.</summary>
    public Func<PaymentCorrectionEditViewModel, bool>? ShowEditor { get; set; }

    /// <summary>Raised so the view can show the read-only details window of a history row.</summary>
    public event Action<RecordDetails>? DetailsRequested;

    [RelayCommand]
    public async Task InitAsync()
    {
        await Scope.InitAsync();
        if (Types.Count == 0) await LoadTypesAsync();
        else await ReloadAsync();
    }

    [RelayCommand]
    private async Task LoadTypesAsync()
    {
        TypesError = string.Empty;
        IsBusy = true;
        StatusMessage = "Loading…";
        try
        {
            var types = await _service.GetTypesAsync();
            if (Types.Count == 0)
                foreach (var type in types) Types.Add(new CorrectionTypeChoice(type));
            if (Types.Count == 0) TypesError = "You have no bill types that can be changed.";
            else Types[0].IsSelected = true;
        }
        catch (Exception ex) { TypesError = $"Failed to load the bill types: {ex.Message}"; }
        finally { IsBusy = false; }

        _ready = Types.Count > 0;
        await ReloadAsync();
    }

    /// <summary>Re-reads the tab on screen; the other one is re-read when it is opened.</summary>
    private Task ReloadAsync()
    {
        if (!_ready) return Task.CompletedTask;
        return IsBillsTab ? Bills.ReloadAsync() : History.ReloadAsync();
    }

    private void FilterChanged()
    {
        _searchPause.Cancel();
        Bills.ResetPage();
        History.ResetPage();
        _ = ReloadAsync();
    }

    partial void OnDateFromChanged(DateTime? value) => FilterChanged();
    partial void OnDateToChanged(DateTime? value) => FilterChanged();
    partial void OnSelectedTenderChanged(CashEnums.Option value) => FilterChanged();

    partial void OnSelectedTabChanged(int value)
    {
        OnPropertyChanged(nameof(IsBillsTab));
        _ = ReloadAsync();
    }

    partial void OnSearchTextChanged(string value) => _ = _searchPause.RunAsync(() =>
    {
        FilterChanged();
        return Task.CompletedTask;
    });

    [RelayCommand]
    private void SearchNow() => FilterChanged();

    [RelayCommand]
    private void SelectType(CorrectionTypeChoice? choice)
    {
        if (choice == null || choice.Value == SelectedType) return;
        foreach (var type in Types) type.IsSelected = type == choice;
        FilterChanged();
    }

    [RelayCommand]
    public Task RefreshAsync() => Types.Count == 0 ? LoadTypesAsync() : ReloadAsync();

    private CorrectionQuery Query()
    {
        var (from, to) = QueryDate.Range(DateFrom, DateTo);
        var search = SearchText.Trim();
        return new CorrectionQuery(SelectedType, search.Length == 0 ? null : search, Scope.StoreId, from, to,
            SelectedTender.Value);
    }

    private Task<PagedResponse<CorrectionBill>> FetchBillsAsync(int page, int limit) =>
        _service.ListBillsAsync(Query(), page, limit);

    private Task<PagedResponse<CorrectionHistoryRow>> FetchHistoryAsync(int page, int limit) =>
        _service.ListHistoryAsync(Query(), page, limit);

    [RelayCommand]
    private async Task ChangeBillAsync(CorrectionBill? bill)
    {
        if (bill == null || ShowEditor == null) return;
        if (ShowEditor(new PaymentCorrectionEditViewModel(_service, bill.Type, bill.Id))) await ReloadAsync();
    }

    [RelayCommand]
    private void ViewChange(CorrectionHistoryRow? row)
    {
        if (row != null) DetailsRequested?.Invoke(RecordDetailsBuilder.ForCorrection(row));
    }
}
