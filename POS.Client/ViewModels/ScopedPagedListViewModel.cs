using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;

namespace POS.Client.ViewModels;

/// <summary>
/// Reusable base for paged, store-scoped list screens (Other Income, Inventory Loss,
/// Stock Audit, Branch Requests):
///   Super admin -> store filter (All Stores + each store).
///   Store user  -> pinned to their own store (read-only label).
/// Subclasses supply <see cref="FetchAsync"/> and the module key used for RBAC.
/// </summary>
public abstract partial class ScopedPagedListViewModel<T> : BaseViewModel, IExportableList
{
    private const int PageSize = 25;
    private bool _initialized;

    protected readonly IStoreService StoreService;
    protected readonly IAuthService AuthService;
    protected readonly IPermissionService Permissions;
    private readonly string _moduleKey;
    private readonly ITabularExportService _exporter;

    [ObservableProperty] private bool _isSuperAdmin;
    [ObservableProperty] private string _scopeLabel = string.Empty;
    [ObservableProperty] private Store? _selectedStore;

    [ObservableProperty] private int _currentPage = 1;
    [ObservableProperty] private int _totalPages = 1;
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private bool _hasNextPage;
    [ObservableProperty] private bool _hasPrevPage;
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private T? _selectedItem;

    public ObservableCollection<Store> Stores { get; } = new();
    public ObservableCollection<T> Items { get; } = new();

    public bool CanCreate => Permissions.CanCreate(_moduleKey);
    public bool CanUpdate => Permissions.CanUpdate(_moduleKey);

    protected ScopedPagedListViewModel(
        IStoreService storeService, IAuthService authService, IPermissionService permissions, string moduleKey,
        ITabularExportService exporter)
    {
        _exporter = exporter;
        StoreService = storeService;
        AuthService = authService;
        Permissions = permissions;
        _moduleKey = moduleKey;
    }

    /// <summary>Noun shown while loading / in the empty state, e.g. "losses".</summary>
    protected abstract string EntityLabel { get; }

    protected abstract Task<PagedResponse<T>> FetchAsync(string? storeId, int page, int limit);

    /// <summary>Hook for subclasses to refresh headline stats after each load.</summary>
    protected virtual Task AfterLoadAsync() => Task.CompletedTask;

    /// <summary>Store id to filter/create against (null = all stores, super admin only).</summary>
    public string? ScopedStoreId()
    {
        if (!IsSuperAdmin) return AuthService.CurrentUser?.StoreId;
        return string.IsNullOrEmpty(SelectedStore?.Id) ? null : SelectedStore!.Id;
    }

    [RelayCommand]
    public async Task InitAsync()
    {
        if (_initialized) { await LoadAsync(); return; }

        var user = AuthService.CurrentUser;
        IsSuperAdmin = user != null && string.IsNullOrEmpty(user.StoreId);

        if (IsSuperAdmin)
        {
            Stores.Clear();
            Stores.Add(new Store { Id = string.Empty, Name = "All Stores" });
            try { foreach (var s in await StoreService.GetAllAsync()) Stores.Add(s); }
            catch (Exception ex) { SetError($"Failed to load stores: {ex.Message}"); }
            SelectedStore = Stores[0];
        }
        else
        {
            ScopeLabel = string.IsNullOrWhiteSpace(user?.StoreName) ? "My Store" : user!.StoreName!;
        }

        _initialized = true;
        await OnInitializedAsync();
        await LoadAsync();
    }

    protected virtual Task OnInitializedAsync() => Task.CompletedTask;

    partial void OnSelectedStoreChanged(Store? value) => ReloadFromFirstPage();

    partial void OnIsSuperAdminChanged(bool value) => OnScopeResolved();

    /// <summary>Called once the user's scope (store-pinned vs all-stores) is known.</summary>
    protected virtual void OnScopeResolved() { }

    /// <summary>Call from filter setters; resets to page 1 and reloads.</summary>
    protected void ReloadFromFirstPage()
    {
        if (!_initialized) return;
        CurrentPage = 1;
        _ = LoadAsync();
    }

    [RelayCommand]
    public Task RefreshAsync() => LoadAsync();

    protected async Task LoadAsync()
    {
        SetBusy(true, $"Loading {EntityLabel}…");
        try
        {
            var result = await FetchAsync(ScopedStoreId(), CurrentPage, PageSize);
            Items.Clear();
            foreach (var row in result.Items) Items.Add(row);
            TotalCount = result.TotalCount;
            TotalPages = Math.Max(1, result.TotalPages);
            HasNextPage = CurrentPage < TotalPages;
            HasPrevPage = CurrentPage > 1;
            IsEmpty = Items.Count == 0;
            await AfterLoadAsync();
        }
        catch (Exception ex)
        {
            SetError($"Failed to load {EntityLabel}: {ex.Message}");
            IsEmpty = Items.Count == 0;
        }
        finally { SetBusy(false, string.Empty); }
    }

    // -- Excel / PDF export (IExportableList): subclasses only declare ExportTitle + ExportColumns --
    private bool _exportScoped;
    private string? _exportStoreId;

    public bool CanExport => Permissions.CanExport(_moduleKey);

    public virtual string ExportTitle => EntityLabel;

    public virtual IReadOnlyList<ExportColumn> ExportColumns => Array.Empty<ExportColumn>();

    /// <summary>Screen-specific filters (type / source / status) to print under the title.</summary>
    protected virtual IEnumerable<(string, string)> ExtraExportFilters() => Enumerable.Empty<(string, string)>();

    public string? ExportScope => ScopeName();

    private string ScopeName() => IsSuperAdmin ? (SelectedStore?.Name ?? "All Stores") : ScopeLabel;

    public IReadOnlyList<(string, string)> ExportFilterSummary()
    {
        var items = new List<(string, string)> { ("Store", ScopeName()) };
        items.AddRange(ExtraExportFilters());
        return items;
    }

    /// <summary>Freezes the store scope so a mid-export combo change cannot alter the result.</summary>
    public void BeginExport()
    {
        _exportStoreId = ScopedStoreId();
        _exportScoped = true;
    }

    public async Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        var result = await FetchAsync(_exportScoped ? _exportStoreId : ScopedStoreId(), page, pageSize);
        return new ExportPage(result.Items.Select(i => (object)i!).ToList(), result.TotalCount);
    }

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);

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
}
