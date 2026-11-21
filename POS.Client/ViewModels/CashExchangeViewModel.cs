using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;
using POS.Client.Views.Cash;

namespace POS.Client.ViewModels;

/// <summary>
/// Cash ↔ Online Exchanges — log of cash-for-online swaps (and vice versa).
///   Super admin -> store filter (All + each store).
///   Store user  -> pinned to own store.
/// </summary>
public partial class CashExchangeViewModel : BaseViewModel, IExportableList
{
    private readonly ICashExchangeService _exchanges;
    private readonly IStoreService _storeService;
    private readonly IAuthService _authService;
    private readonly IPermissionService _permissions;
    private readonly ITabularExportService _exporter;

    private const int PageSize = 25;
    private bool _initialized;

    [ObservableProperty] private bool _isSuperAdmin;
    [ObservableProperty] private string _scopeLabel = string.Empty;
    [ObservableProperty] private Store? _selectedStore;
    [ObservableProperty] private CashEnums.Option? _selectedDirectionFilter;

    [ObservableProperty] private int _currentPage = 1;
    [ObservableProperty] private int _totalPages = 1;
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private bool _hasNextPage;
    [ObservableProperty] private bool _hasPrevPage;
    [ObservableProperty] private bool _isEmpty;

    public ObservableCollection<Store> Stores { get; } = new();
    public ObservableCollection<CashExchange> Exchanges { get; } = new();
    public IReadOnlyList<CashEnums.Option> DirectionFilters => CashEnums.ExchangeDirectionFilterOptions;

    public bool CanCreate => _permissions.CanCreate(AppModules.CashExchanges);

    public CashExchangeViewModel(
        ICashExchangeService exchanges,
        IStoreService storeService,
        IAuthService authService,
        IPermissionService permissions,
        ITabularExportService exporter)
    {
        _exchanges = exchanges;
        _storeService = storeService;
        _authService = authService;
        _permissions = permissions;
        _exporter = exporter;
        _selectedDirectionFilter = DirectionFilters[0];
    }

    [RelayCommand]
    public async Task InitAsync()
    {
        if (_initialized) { await LoadAsync(); return; }

        var user = _authService.CurrentUser;
        IsSuperAdmin = user != null && string.IsNullOrEmpty(user.StoreId);

        if (IsSuperAdmin)
        {
            Stores.Clear();
            Stores.Add(new Store { Id = string.Empty, Name = "All Stores" });
            try
            {
                foreach (var s in await _storeService.GetAllAsync()) Stores.Add(s);
            }
            catch (Exception ex) { SetError($"Failed to load stores: {ex.Message}"); }
            SelectedStore = Stores[0];
        }
        else
        {
            ScopeLabel = string.IsNullOrWhiteSpace(user?.StoreName) ? "My Store" : user!.StoreName!;
        }

        _initialized = true;
        await LoadAsync();
    }

    partial void OnSelectedStoreChanged(Store? value)
    {
        if (!_initialized) return;
        CurrentPage = 1;
        _ = LoadAsync();
    }

    partial void OnSelectedDirectionFilterChanged(CashEnums.Option? value)
    {
        if (!_initialized) return;
        CurrentPage = 1;
        _ = LoadAsync();
    }

    private string? ScopedStoreId()
    {
        if (!IsSuperAdmin) return _authService.CurrentUser?.StoreId;
        return string.IsNullOrEmpty(SelectedStore?.Id) ? null : SelectedStore!.Id;
    }

    [RelayCommand]
    public Task RefreshAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        SetBusy(true, "Loading exchanges…");
        try
        {
            var result = await _exchanges.ListAsync(
                storeId: ScopedStoreId(),
                direction: SelectedDirectionFilter?.Value,
                page: CurrentPage,
                limit: PageSize);

            Exchanges.Clear();
            foreach (var e in result.Items) Exchanges.Add(e);
            TotalCount = result.TotalCount;
            TotalPages = Math.Max(1, result.TotalPages);
            HasNextPage = CurrentPage < TotalPages;
            HasPrevPage = CurrentPage > 1;
            IsEmpty = Exchanges.Count == 0;
        }
        catch (Exception ex)
        {
            SetError($"Failed to load exchanges: {ex.Message}");
            IsEmpty = Exchanges.Count == 0;
        }
        finally { SetBusy(false, string.Empty); }
    }

    [RelayCommand]
    public async Task NextPageAsync()
    {
        if (!HasNextPage) return;
        CurrentPage++;
        await LoadAsync();
    }

    [RelayCommand]
    public async Task PrevPageAsync()
    {
        if (!HasPrevPage) return;
        CurrentPage--;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task NewExchangeAsync()
    {
        if (!CanCreate) { DialogService.Warning("You don't have permission.", "Access Denied"); return; }
        var preStore = IsSuperAdmin
            ? (string.IsNullOrEmpty(SelectedStore?.Id) ? null : SelectedStore!.Id)
            : _authService.CurrentUser?.StoreId;
        var dlg = new ExchangeWindow(_exchanges, _storeService, IsSuperAdmin, preStore)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        if (dlg.ShowDialog() == true) await LoadAsync();
    }

    // ── Export (Excel / PDF) ───────────────────────────────────────────
    public bool CanExport => _permissions.CanExport(AppModules.CashExchanges);

    public string ExportTitle => "Cash Exchanges";

    public IReadOnlyList<ExportColumn> ExportColumns { get; } = ExportColumnBuilder.For<CashExchange>()
        .Text("Date", e => e.ExchangeDateDisplay)
        .Text("Store", e => e.StoreName)
        .Text("Direction", e => e.DirectionLabel)
        .Currency("Amount", e => e.Amount, ExportTotal.Sum)
        .Text("Party", e => e.PartyDisplay)
        .Text("Online Mode", e => e.OnlineModeLabel)
        .Text("Online Ref", e => e.OnlineRef)
        .Text("Notes", e => e.Notes)
        .Build();

    public IReadOnlyList<(string, string)> ExportFilterSummary()
    {
        var list = new List<(string, string)>();
        if (IsSuperAdmin && SelectedStore != null) list.Add(("Store", SelectedStore.Name));
        else if (!string.IsNullOrEmpty(ScopeLabel)) list.Add(("Store", ScopeLabel));
        if (!string.IsNullOrEmpty(SelectedDirectionFilter?.Value)) list.Add(("Direction", SelectedDirectionFilter.Label));
        return list;
    }

    public async Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        var result = await _exchanges.ListAsync(
            storeId: ScopedStoreId(),
            direction: SelectedDirectionFilter?.Value,
            page: page,
            limit: pageSize);
        return new ExportPage(result.Items.Cast<object>().ToList(), result.TotalCount);
    }

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
