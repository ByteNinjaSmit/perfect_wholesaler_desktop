using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Import;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.StockReduction;

/// <summary>A new stock reduction entry: location, date, reason and product lines.</summary>
public partial class StockReductionEntryViewModel : BaseViewModel
{
    private const string Title = StockReductionConstants.Title;

    private readonly IStockReductionService _stock;
    private readonly IStockLocationProvider _locations;
    private readonly IStockReductionExcelImportService _import;
    private readonly IPermissionService _permissions;

    // One id per window, reused on every retry: the server then never posts the entry twice.
    private readonly string _clientRequestId = Guid.NewGuid().ToString();

    // Bumped on every location change, so a late stock reply for the previous location is ignored.
    private int _locationVersion;

    // True when a post may have reached the server but its reply was lost: the retry must then reach the
    // server (it returns the original), not be blocked by the stock that post already removed.
    private bool _postUnconfirmed;

    [ObservableProperty] private StockLocation? _selectedLocation;
    [ObservableProperty] private DateTime? _asOfDate;
    [ObservableProperty] private string _reason = string.Empty;

    public StockReductionEntryViewModel(
        IStockReductionService stock, IStockLocationProvider locations,
        IStockReductionExcelImportService import, IPermissionService permissions)
    {
        _stock = stock;
        _locations = locations;
        _import = import;
        _permissions = permissions;

        MaxDate = IstDateTime.Today;
        MinDate = OpeningStockRules.FinancialYearStart(MaxDate);
        _asOfDate = MaxDate;
        Lines.CollectionChanged += OnLinesChanged;
    }

    public ObservableCollection<StockLocation> Locations { get; } = new();
    public ObservableCollection<StockReductionLine> Lines { get; } = new();

    public DateTime MinDate { get; }
    public DateTime MaxDate { get; }

    public int LineCount => Lines.Count;
    public decimal TotalQty => Lines.Sum(l => l.Qty);

    /// <summary>True once the server has accepted the entry.</summary>
    public bool WasSaved { get; private set; }

    /// <summary>Raised after a successful save so the window can close.</summary>
    public event Action? Saved;

    /// <summary>Loads the locations and preselects the store, or the warehouse when <paramref name="storeId"/> is null.</summary>
    public async Task LoadAsync(string? storeId)
    {
        try
        {
            var list = await _locations.GetForCurrentUserAsync();
            Locations.Clear();
            foreach (var location in list) Locations.Add(location);
            SelectedLocation = (storeId == null
                    ? list.FirstOrDefault(l => l.IsWarehouse)
                    : list.FirstOrDefault(l => l.StoreId == storeId))
                ?? list.FirstOrDefault();
        }
        catch (Exception ex) { SetError($"Failed to load locations: {ex.Message}"); }
    }

    partial void OnSelectedLocationChanged(StockLocation? value)
    {
        _locationVersion++;
        foreach (var line in Lines) line.Available = null;
        _ = ShowAvailabilityAsync(Lines.ToList());
    }

    // ── Available stock ────────────────────────────────────────────────

    /// <summary>Fills "In Stock" for the lines. Throws when the server cannot be asked.</summary>
    private async Task FetchAvailabilityAsync(IReadOnlyList<StockReductionLine> lines)
    {
        if (SelectedLocation is not { } location || lines.Count == 0) return;

        var version = _locationVersion;
        var reply = await _stock.AvailabilityAsync(new StockAvailabilityRequest
        {
            LocationType = LocationTypeOf(location),
            LocationId = location.Id,
            ProductIds = lines.Select(l => l.ProductId).ToList(),
        });
        if (version != _locationVersion) return;   // the location changed while waiting

        var available = reply.Items.ToDictionary(i => i.ProductId, i => i.Available);
        foreach (var line in lines)
            if (available.TryGetValue(line.ProductId, out var qty)) line.Available = qty;
    }

    /// <summary>Background refresh: a failure only leaves "…" in the grid, because Save asks again.</summary>
    private async Task ShowAvailabilityAsync(IReadOnlyList<StockReductionLine> lines)
    {
        try
        {
            await FetchAvailabilityAsync(lines);
            if (!IsBusy) StatusMessage = string.Empty;
        }
        catch (Exception ex) { StatusMessage = $"Could not check the stock: {ex.Message}"; }
    }

    // ── Lines ──────────────────────────────────────────────────────────

    /// <summary>
    /// Adds the scanned / picked product, or bumps the quantity when it is already listed. Inactive
    /// products are allowed: their stock must still be removable.
    /// </summary>
    public void AddProduct(Product product)
    {
        var existing = Lines.FirstOrDefault(l => l.ProductId == product.Id);
        if (existing != null) existing.Qty += 1;
        else if (Lines.Count >= StockReductionConstants.MaxLines)
            DialogService.Warning($"An entry can have at most {StockReductionConstants.MaxLines} lines.", Title);
        else
        {
            var line = new StockReductionLine(product);
            Lines.Add(line);
            _ = ShowAvailabilityAsync(new[] { line });
        }
    }

    [RelayCommand]
    private void RemoveLine(StockReductionLine? line)
    {
        if (line != null) Lines.Remove(line);
    }

    private void OnLinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var line in e.OldItems?.OfType<StockReductionLine>() ?? Enumerable.Empty<StockReductionLine>())
            line.PropertyChanged -= OnLineChanged;
        foreach (var line in e.NewItems?.OfType<StockReductionLine>() ?? Enumerable.Empty<StockReductionLine>())
            line.PropertyChanged += OnLineChanged;
        RaiseTotals();
    }

    private void OnLineChanged(object? sender, PropertyChangedEventArgs e) => RaiseTotals();

    private void RaiseTotals()
    {
        OnPropertyChanged(nameof(LineCount));
        OnPropertyChanged(nameof(TotalQty));
    }

    // ── Excel ──────────────────────────────────────────────────────────

    [RelayCommand]
    private void DownloadTemplate()
    {
        var path = DialogService.PickSaveFile("Save stock reduction template",
            ImportDefaults.ExcelFilter, StockReductionImportColumns.TemplateFileName);
        if (path == null) return;

        try
        {
            _import.WriteTemplate(path);
            DialogService.Info($"Template saved to:\n{path}", Title);
        }
        catch (Exception ex) { DialogService.Error($"Could not save the template: {ex.Message}", Title); }
    }

    [RelayCommand]
    private Task ImportExcelAsync() => RunExclusiveAsync(async () =>
    {
        var path = DialogService.PickOpenFile("Select stock reduction Excel file", ImportDefaults.ExcelFilter);
        if (path != null) await ImportAsync(path);
    });

    /// <summary>Appends the workbook's rows; products already listed are skipped, never summed.</summary>
    public async Task ImportAsync(string path)
    {
        SetBusy(true, "Reading Excel file…");
        try
        {
            var result = await _import.ReadAsync(path);
            var added = 0;
            foreach (var line in result.Lines)
            {
                var problem = AddImportedLine(line);
                if (problem == null) added++;
                else result.Issues.Add(new ImportIssue(line.Row.RowNumber, problem));
            }
            result.Issues.Sort((a, b) => a.RowNumber.CompareTo(b.RowNumber));

            SetBusy(false);
            _ = ShowAvailabilityAsync(Lines.ToList());
            var summary = ImportSummary.Format(result, added, "Review the lines, then press Save.");
            if (result.SkippedCount > 0 || added == 0) DialogService.Warning(summary, Title);
            else DialogService.Info(summary, Title);
        }
        catch (InvalidDataException ex) { SetError(ex.Message); }
        catch (Exception ex) { SetError($"Import failed: {ex.Message}"); }
    }

    private string? AddImportedLine(StockReductionImportLine import)
    {
        if (Lines.Any(l => l.ProductId == import.Product.Id))
            return $"\"{import.Product.Name}\" is already in the list.";
        if (Lines.Count >= StockReductionConstants.MaxLines)
            return $"An entry can have at most {StockReductionConstants.MaxLines} lines.";

        Lines.Add(new StockReductionLine(import.Product) { Qty = import.Row.Quantity });
        return null;
    }

    // ── Save ───────────────────────────────────────────────────────────

    [RelayCommand]
    private Task SaveAsync() => RunExclusiveAsync(SaveCoreAsync);

    private async Task SaveCoreAsync()
    {
        if (WasSaved || !_permissions.CanCreate(AppModules.StockReduction)) return;

        var lines = Lines.ToList();
        var problem = StockReductionRules.Validate(SelectedLocation != null, AsOfDate, IstDateTime.Today, Reason, lines);
        if (problem != null)
        {
            DialogService.Warning(problem, Title);
            return;
        }

        var location = SelectedLocation!;
        var request = BuildRequest(location, AsOfDate!.Value, lines);
        SetBusy(true, "Checking stock…");
        try
        {
            await FetchAvailabilityAsync(lines);
            var shortage = _postUnconfirmed ? null : StockReductionRules.StockProblem(location.Name, lines);
            if (shortage != null)
            {
                SetBusy(false);
                DialogService.Warning(shortage, Title);
                return;
            }

            if (!DialogService.Confirm(
                    StockReductionRules.ConfirmationText(location.Name, lines),
                    "Confirm Stock Reduction"))
            {
                SetBusy(false);
                return;
            }

            SetBusy(true, "Saving…");
            var entry = await PostAsync(request);
            WasSaved = true;
            SetBusy(false);
            DialogService.Info($"Stock reduced. Ref No: {entry?.RefNo}", Title);
            Saved?.Invoke();
        }
        catch (Exception ex) { SetError(ex.Message); }
    }

    private async Task<StockReductionEntry?> PostAsync(CreateStockReductionRequest request)
    {
        try { return await _stock.CreateAsync(request); }
        catch (Exception ex)
        {
            // A 4xx answer proves nothing was posted; anything else leaves the outcome unknown.
            _postUnconfirmed = !(ex is ApiException { StatusCode: { } status } && status < HttpStatusCode.InternalServerError);
            throw;
        }
    }

    private static string LocationTypeOf(StockLocation location) =>
        location.IsWarehouse ? OpeningStockConstants.LocationWarehouse : OpeningStockConstants.LocationStore;

    private CreateStockReductionRequest BuildRequest(StockLocation location, DateTime asOfDate,
                                                     IReadOnlyList<StockReductionLine> lines) => new()
    {
        ClientRequestId = _clientRequestId,
        LocationType = LocationTypeOf(location),
        LocationId = location.Id,
        AsOfDate = asOfDate.ToString(OpeningStockConstants.DateKeyFormat, CultureInfo.InvariantCulture),
        Reason = Reason.Trim(),
        Items = lines.Select(l => new StockReductionLineRequest { ProductId = l.ProductId, Qty = l.Qty }).ToList(),
    };
}
