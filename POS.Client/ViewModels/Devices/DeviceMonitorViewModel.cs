using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models.Devices;
using POS.Client.Services;
using POS.Client.Services.Devices;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Devices;

/// <summary>
/// Help ▸ Monitor: all computers, filtered by tile / store / status / text. A refresh updates the rows in
/// place, so selection, scroll position and a rename in progress survive it.
/// </summary>
public partial class DeviceMonitorViewModel : BaseViewModel
{
    private readonly IDeviceMonitorService _service;
    private readonly IClipboardService _clipboard;
    private readonly List<DeviceRow> _all = new();
    private int _latest;
    private bool _loaded;
    private bool _syncing;

    public DeviceMonitorViewModel(IDeviceMonitorService service, IClipboardService clipboard)
    {
        _service = service;
        _clipboard = clipboard;
        Tiles = new[]
        {
            new MonitorTile(MonitorTileKind.Installed, "Installed", MonitorColors.Navy),
            new MonitorTile(MonitorTileKind.Active, "Active", MonitorColors.Green),
            new MonitorTile(MonitorTileKind.Inactive, "Inactive", MonitorColors.Grey),
            new MonitorTile(MonitorTileKind.PrinterProblems, "Printer problems", MonitorColors.Red),
            new MonitorTile(MonitorTileKind.Outdated, "Old version", MonitorColors.Amber),
        };
        Stores = new ObservableCollection<string> { ListFilterConstants.AllStoresLabel };
        _selectedStore = ListFilterConstants.AllStoresLabel;
        _selectedStatus = StatusOptions[0];
    }

    public IReadOnlyList<MonitorTile> Tiles { get; }
    public ObservableCollection<DeviceRow> Rows { get; } = new();
    public ObservableCollection<string> Stores { get; }
    public ObservableCollection<EventLine> Events { get; } = new();

    public IReadOnlyList<CashEnums.Option> StatusOptions { get; } = new CashEnums.Option[]
    {
        new() { Value = null, Label = "All" },
        new() { Value = DeviceMonitorConstants.Statuses.Active, Label = "Active" },
        new() { Value = DeviceMonitorConstants.Statuses.SignedOut, Label = "Signed out" },
        new() { Value = DeviceMonitorConstants.Statuses.Closed, Label = "Closed" },
        new() { Value = DeviceMonitorConstants.Statuses.Offline, Label = "Offline" },
    };

    [ObservableProperty] private string _selectedStore;
    [ObservableProperty] private CashEnums.Option _selectedStatus;
    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasSelection), nameof(GridSelection))] private DeviceRow? _selectedRow;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private string _healthText = string.Empty;
    [ObservableProperty] private string _healthColor = MonitorColors.Grey;
    [ObservableProperty] private string _updatedText = string.Empty;
    [ObservableProperty] private string _notice = string.Empty;
    [ObservableProperty] private bool _isRenaming;
    [ObservableProperty] private string _renameText = string.Empty;

    public bool HasSelection => SelectedRow != null;

    /// <summary>The grid's selection. It may drop its row while rows are re-ordered; that must not close the details.</summary>
    public DeviceRow? GridSelection
    {
        get => SelectedRow;
        set { if (!_syncing && value != null) SelectedRow = value; }
    }

    [RelayCommand]
    public async Task RefreshAsync()
    {
        var request = ++_latest;
        if (!_loaded) IsLoading = true;
        HasError = false;
        try
        {
            var list = await _service.ListAsync();
            if (request != _latest) return;
            Apply(list);
            _loaded = true;
            Notice = string.Empty;
            UpdatedText = $"Updated {IstDateTime.Now:hh:mm:ss tt}";
            await LoadEventsAsync();
        }
        catch (Exception ex)
        {
            if (request != _latest) return;
            // Data already on screen stays; only the very first load shows the error state.
            if (_loaded) Notice = $"Not updated: {ex.Message}";
            else { ErrorMessage = ex.Message; HasError = true; }
        }
        finally
        {
            if (request == _latest) IsLoading = false;
        }
    }

    [RelayCommand]
    private Task RetryAsync() => RefreshAsync();

    private void Apply(DeviceList list)
    {
        var now = ServerClock.UtcNow;
        var known = _all.ToDictionary(r => r.Id);
        _all.Clear();
        _syncing = true;
        foreach (var info in list.Devices)
        {
            if (known.TryGetValue(info.Id, out var row)) row.Update(info, now);
            else row = new DeviceRow(info, now);
            _all.Add(row);
        }
        _syncing = false;

        foreach (var tile in Tiles)
            tile.Count = tile.Kind switch
            {
                MonitorTileKind.Installed => list.Summary.Installed,
                MonitorTileKind.Active => list.Summary.Active,
                MonitorTileKind.Inactive => list.Summary.Inactive,
                MonitorTileKind.PrinterProblems => list.Summary.PrinterProblems,
                _ => list.Summary.Outdated,
            };

        var troubled = _all.Count(r => r.HasProblems);
        (HealthText, HealthColor) = _all.Count == 0 ? (string.Empty, MonitorColors.Grey)
            : troubled == 0 ? ("✔  All computers OK", MonitorColors.Green)
            : ($"⚠  {troubled} {(troubled == 1 ? "computer needs" : "computers need")} attention", MonitorColors.Amber);

        SyncStores();
        if (SelectedRow != null && !_all.Contains(SelectedRow)) SelectedRow = null;
        ApplyFilter();
    }

    private void SyncStores()
    {
        var wanted = _all.Select(r => r.StoreName).Distinct().OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .Prepend(ListFilterConstants.AllStoresLabel).ToList();
        if (Stores.SequenceEqual(wanted)) return;
        var keep = wanted.Contains(SelectedStore) ? SelectedStore : ListFilterConstants.AllStoresLabel;
        for (var i = Stores.Count - 1; i >= 0; i--)
            if (!wanted.Contains(Stores[i])) Stores.RemoveAt(i);
        for (var i = 0; i < wanted.Count; i++)
            if (i >= Stores.Count || Stores[i] != wanted[i]) Stores.Insert(i, wanted[i]);
        SelectedStore = keep;
    }

    private bool Shows(DeviceRow row) =>
        (Tiles.FirstOrDefault(t => t.IsSelected)?.Accepts(row) ?? true)
        && (SelectedStore == null || SelectedStore == ListFilterConstants.AllStoresLabel || row.StoreName == SelectedStore)
        && (SelectedStatus?.Value == null || row.Info.Status == SelectedStatus.Value)
        && row.Matches(SearchText.Trim());

    // Moves and inserts instead of clearing, so the grid keeps its scroll position.
    private void ApplyFilter()
    {
        var wanted = _all.Where(Shows).ToList();
        _syncing = true;
        for (var i = Rows.Count - 1; i >= 0; i--)
            if (!wanted.Contains(Rows[i])) Rows.RemoveAt(i);
        for (var i = 0; i < wanted.Count; i++)
        {
            var at = Rows.IndexOf(wanted[i]);
            if (at < 0) Rows.Insert(i, wanted[i]);
            else if (at != i) Rows.Move(at, i);
        }
        _syncing = false;
        IsEmpty = _loaded && Rows.Count == 0;
        OnPropertyChanged(nameof(GridSelection));
    }

    partial void OnSelectedStoreChanged(string value) => FilterChanged();
    partial void OnSelectedStatusChanged(CashEnums.Option value) => FilterChanged();
    partial void OnSearchTextChanged(string value) => FilterChanged();

    private void FilterChanged()
    {
        if (_loaded) ApplyFilter();
    }

    [RelayCommand]
    private void SelectTile(MonitorTile tile)
    {
        var select = !tile.IsSelected && tile.Kind != MonitorTileKind.Installed;
        foreach (var other in Tiles) other.IsSelected = select && other == tile;
        FilterChanged();
    }

    partial void OnSelectedRowChanged(DeviceRow? value)
    {
        IsRenaming = false;
        Events.Clear();
        _ = LoadEventsAsync();
    }

    private async Task LoadEventsAsync()
    {
        var row = SelectedRow;
        if (row == null) return;
        try
        {
            var detail = await _service.GetAsync(row.Id);
            if (row != SelectedRow) return;
            var lines = detail.Events
                .Select(e => new EventLine(DeviceDetailBuilder.When(e.At), e.Text ?? e.Type ?? string.Empty)).ToList();
            if (Events.SequenceEqual(lines)) return;
            Events.Clear();
            foreach (var line in lines) Events.Add(line);
        }
        catch (Exception ex) { Notice = $"Activity not loaded: {ex.Message}"; }
    }

    [RelayCommand]
    private void CloseDetails() => SelectedRow = null;

    [RelayCommand]
    private void StartRename()
    {
        if (SelectedRow == null) return;
        RenameText = SelectedRow.Info.Label ?? string.Empty;
        IsRenaming = true;
    }

    [RelayCommand]
    private void CancelRename() => IsRenaming = false;

    [RelayCommand]
    private Task SaveRenameAsync() => RunExclusiveAsync(async () =>
    {
        if (SelectedRow is not { } row) return;
        var label = RenameText.Trim();
        if (label.Length > DeviceMonitorConstants.MaxLabelLength) label = label[..DeviceMonitorConstants.MaxLabelLength];
        try
        {
            await _service.RenameAsync(row.Id, label);
            IsRenaming = false;
            await RefreshAsync();
        }
        catch (Exception ex) { DialogService.Error(ex.Message, "Rename"); }
    });

    [RelayCommand]
    private Task RemoveAsync() => RunExclusiveAsync(async () =>
    {
        if (SelectedRow is not { CanRemove: true } row) return;
        if (!DialogService.Confirm(
                $"Remove \"{row.Name}\" from the list?\n\nIt comes back when someone signs in on it again.",
                "Remove computer")) return;
        try
        {
            await _service.RemoveAsync(row.Id);
            SelectedRow = null;
        }
        catch (Exception ex) { DialogService.Error(ex.Message, "Remove computer"); }
        await RefreshAsync();
    });

    [RelayCommand]
    private void Copy(string? text)
    {
        if (!string.IsNullOrWhiteSpace(text))
            Notice = _clipboard.TrySetText(text) ? $"Copied {text}" : "Could not copy, try again";
    }
}
