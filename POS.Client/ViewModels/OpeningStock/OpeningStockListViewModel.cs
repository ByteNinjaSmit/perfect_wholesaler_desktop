using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.Views.Common;

namespace POS.Client.ViewModels.OpeningStock;

/// <summary>Posted opening stock entries: filter by location / status, view lines, cancel.</summary>
public partial class OpeningStockListViewModel : ScopedPagedListViewModel<OpeningStockEntry>
{
    private const string Title = OpeningStockConstants.Title;

    private readonly IOpeningStockService _stock;
    private readonly IStockLocationProvider _locationProvider;

    [ObservableProperty] private StockLocation? _selectedLocation;
    [ObservableProperty] private BusinessOpsEnums.Option? _selectedStatus;
    [ObservableProperty] private OpeningStockEntry? _detail;

    public OpeningStockListViewModel(
        IOpeningStockService stock, IStockLocationProvider locations,
        IStoreService storeService, IAuthService authService, IPermissionService permissions,
        ITabularExportService exporter)
        : base(storeService, authService, permissions, AppModules.OpeningStock, exporter)
    {
        _stock = stock;
        _locationProvider = locations;
        _selectedStatus = StatusFilters[0];
    }

    public ObservableCollection<StockLocation> Locations { get; } = new();

    public IReadOnlyList<BusinessOpsEnums.Option> StatusFilters { get; } = new[]
    {
        new BusinessOpsEnums.Option { Value = string.Empty, Label = "All" },
        StatusOption(OpeningStockConstants.StatusPosted),
        StatusOption(OpeningStockConstants.StatusPartiallyReversed),
        StatusOption(OpeningStockConstants.StatusCancelled),
    };

    private static BusinessOpsEnums.Option StatusOption(string status) =>
        new() { Value = status, Label = OpeningStockConstants.StatusLabel(status) };

    protected override string EntityLabel => "opening stock entries";

    public bool CanCancel => Permissions.CanDelete(AppModules.OpeningStock);

    public bool CanCancelDetail => CanCancel && Detail is { IsCancellable: true };

    /// <summary>True once an entry was cancelled, so the caller refreshes its stock grid.</summary>
    public bool DataChanged { get; private set; }

    /// <summary>Asks for the cancellation reason; null = the user backed out.</summary>
    public Func<OpeningStockEntry, string?> AskCancelReason { get; set; } = PromptForReason;

    private static string? PromptForReason(OpeningStockEntry entry)
    {
        var dialog = new TextInputDialog("Cancel Opening Stock", $"Reason for cancelling entry {entry.RefNo}:")
        {
            Owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive),
        };
        return dialog.ShowDialog() == true ? dialog.Value : null;
    }

    protected override async Task OnInitializedAsync()
    {
        Locations.Clear();
        Locations.Add(new StockLocation { Name = "All locations" });
        try
        {
            foreach (var location in await _locationProvider.GetForCurrentUserAsync()) Locations.Add(location);
        }
        catch (Exception ex) { SetError($"Failed to load locations: {ex.Message}"); }
        SelectedLocation = Locations[0];
    }

    partial void OnSelectedLocationChanged(StockLocation? oldValue, StockLocation? newValue)
    {
        if (oldValue != null) ReloadFromFirstPage();   // the initial preselect is loaded by InitAsync
    }

    partial void OnSelectedStatusChanged(BusinessOpsEnums.Option? value) => ReloadFromFirstPage();

    protected override async Task<PagedResponse<OpeningStockEntry>> FetchAsync(string? storeId, int page, int limit)
    {
        // The warehouse is a location too, so this screen filters by its own combo, not the base store scope.
        var location = string.IsNullOrEmpty(SelectedLocation?.Id) ? null : SelectedLocation;
        var type = location == null ? null
            : location.IsWarehouse ? OpeningStockConstants.LocationWarehouse : OpeningStockConstants.LocationStore;

        var result = await _stock.ListAsync(type, location?.Id, SelectedStatus?.Value, page, limit);
        foreach (var entry in result.Items) ResolveLocationName(entry);
        return result;
    }

    private void ResolveLocationName(OpeningStockEntry entry) =>
        entry.ResolvedLocationName = Locations.FirstOrDefault(l => l.Id.Length > 0 && l.Id == entry.LocationId)?.Name;

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(SelectedItem)) _ = LoadDetailAsync(SelectedItem);
    }

    private async Task LoadDetailAsync(OpeningStockEntry? selected)
    {
        Detail = null;
        if (selected == null) return;
        try
        {
            var full = await _stock.GetByIdAsync(selected.Id);
            if (!ReferenceEquals(SelectedItem, selected) || full == null) return;   // selection moved on
            ResolveLocationName(full);
            Detail = full;
        }
        catch (Exception ex) { SetError($"Failed to load the entry: {ex.Message}"); }
    }

    partial void OnDetailChanged(OpeningStockEntry? value) => OnPropertyChanged(nameof(CanCancelDetail));

    [RelayCommand]
    private Task CancelEntryAsync() => RunExclusiveAsync(CancelEntryCoreAsync);

    private async Task CancelEntryCoreAsync()
    {
        var entry = Detail;
        if (entry == null || !CanCancelDetail) return;

        var reason = AskCancelReason(entry)?.Trim();
        if (string.IsNullOrEmpty(reason)) return;

        SetBusy(true, "Cancelling…");
        try
        {
            var updated = await _stock.CancelAsync(entry.Id, reason);
            DataChanged = true;
            SetBusy(false);
            DialogService.Info(updated?.Status == OpeningStockConstants.StatusPartiallyReversed
                ? $"Entry {entry.RefNo} was only partially reversed: stock already sold or reserved stays."
                : $"Entry {entry.RefNo} cancelled.", Title);
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
            return;
        }
        await LoadAsync();
    }
}
