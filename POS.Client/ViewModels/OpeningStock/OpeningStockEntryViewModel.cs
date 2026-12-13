using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Import;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.OpeningStock;

/// <summary>A new opening stock entry: location, date, reason and product lines.</summary>
public partial class OpeningStockEntryViewModel : BaseViewModel
{
    private const string Title = OpeningStockConstants.Title;

    private readonly IOpeningStockService _stock;
    private readonly IStockLocationProvider _locations;
    private readonly IOpeningStockExcelImportService _import;
    private readonly IPermissionService _permissions;

    // One id per window, reused on every retry: the server then never posts the entry twice.
    private readonly string _clientRequestId = Guid.NewGuid().ToString();

    [ObservableProperty] private StockLocation? _selectedLocation;
    [ObservableProperty] private DateTime? _asOfDate;
    [ObservableProperty] private string _reason = string.Empty;

    public OpeningStockEntryViewModel(
        IOpeningStockService stock, IStockLocationProvider locations,
        IOpeningStockExcelImportService import, IPermissionService permissions)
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
    public ObservableCollection<OpeningStockLine> Lines { get; } = new();

    public DateTime MinDate { get; }
    public DateTime MaxDate { get; }

    public int LineCount => Lines.Count;
    public decimal TotalQty => Lines.Sum(l => l.Qty);
    public decimal TotalValue => Lines.Sum(l => l.Value);

    /// <summary>True once the server has accepted the entry.</summary>
    public bool WasSaved { get; private set; }

    /// <summary>Raised after a successful save so the window can close.</summary>
    public event Action? Saved;

    private bool IsWarehouse => SelectedLocation?.IsWarehouse ?? false;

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
        foreach (var line in Lines) line.PrefillCost(IsWarehouse);
    }

    // ── Lines ──────────────────────────────────────────────────────────

    /// <summary>Adds the scanned / picked product, or bumps the quantity when it is already listed.</summary>
    public void AddProduct(Product product)
    {
        if (!product.IsActive)
        {
            DialogService.Warning($"Product \"{product.Name}\" is inactive.", Title);
            return;
        }

        var existing = Lines.FirstOrDefault(l => l.ProductId == product.Id);
        if (existing != null) existing.Qty += 1;
        else if (Lines.Count >= OpeningStockConstants.MaxLines)
            DialogService.Warning($"An entry can have at most {OpeningStockConstants.MaxLines} lines.", Title);
        else Lines.Add(new OpeningStockLine(product, IsWarehouse));
    }

    [RelayCommand]
    private void RemoveLine(OpeningStockLine? line)
    {
        if (line != null) Lines.Remove(line);
    }

    private void OnLinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var line in e.OldItems?.OfType<OpeningStockLine>() ?? Enumerable.Empty<OpeningStockLine>())
            line.PropertyChanged -= OnLineChanged;
        foreach (var line in e.NewItems?.OfType<OpeningStockLine>() ?? Enumerable.Empty<OpeningStockLine>())
            line.PropertyChanged += OnLineChanged;
        RaiseTotals();
    }

    private void OnLineChanged(object? sender, PropertyChangedEventArgs e) => RaiseTotals();

    private void RaiseTotals()
    {
        OnPropertyChanged(nameof(LineCount));
        OnPropertyChanged(nameof(TotalQty));
        OnPropertyChanged(nameof(TotalValue));
    }

    // ── Excel ──────────────────────────────────────────────────────────

    [RelayCommand]
    private void DownloadTemplate()
    {
        var path = DialogService.PickSaveFile("Save opening stock template",
            ImportDefaults.ExcelFilter, OpeningStockImportColumns.TemplateFileName);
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
        var path = DialogService.PickOpenFile("Select opening stock Excel file", ImportDefaults.ExcelFilter);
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
            var summary = ImportSummary.Format(result, added, "Review the lines, then press Save.");
            if (result.SkippedCount > 0 || added == 0) DialogService.Warning(summary, Title);
            else DialogService.Info(summary, Title);
        }
        catch (InvalidDataException ex) { SetError(ex.Message); }
        catch (Exception ex) { SetError($"Import failed: {ex.Message}"); }
    }

    private string? AddImportedLine(OpeningStockImportLine import)
    {
        if (Lines.Any(l => l.ProductId == import.Product.Id))
            return $"\"{import.Product.Name}\" is already in the list.";
        if (Lines.Count >= OpeningStockConstants.MaxLines)
            return $"An entry can have at most {OpeningStockConstants.MaxLines} lines.";

        var row = import.Row;
        var line = new OpeningStockLine(import.Product, IsWarehouse) { Qty = row.Quantity };
        if (row.PurchaseRate is { } cost) line.PurchaseRate = cost;
        if (row.Mrp is { } mrp) line.Mrp = mrp;
        if (row.RetailRate is { } retail) line.RetailRate = retail;
        if (row.WholesaleRate is { } wholesale) line.WholesaleRate = wholesale;
        Lines.Add(line);
        return null;
    }

    // ── Save ───────────────────────────────────────────────────────────

    [RelayCommand]
    private Task SaveAsync() => RunExclusiveAsync(SaveCoreAsync);

    private async Task SaveCoreAsync()
    {
        if (WasSaved || !_permissions.CanCreate(AppModules.OpeningStock)) return;

        var lines = Lines.ToList();
        var problem = OpeningStockRules.Validate(SelectedLocation != null, AsOfDate, IstDateTime.Today, Reason, lines);
        if (problem != null)
        {
            DialogService.Warning(problem, Title);
            return;
        }

        var location = SelectedLocation!;
        var request = BuildRequest(location, AsOfDate!.Value, lines);
        SetBusy(true, "Checking existing stock…");
        try
        {
            var preview = await _stock.PreviewAsync(new OpeningStockPreviewRequest
            {
                LocationType = request.LocationType,
                LocationId = request.LocationId,
                ProductIds = request.Items.Select(i => i.ProductId).ToList(),
            });

            if (!DialogService.Confirm(
                    OpeningStockRules.ConfirmationText(location.Name, lines, preview.Warnings),
                    "Confirm Opening Stock"))
            {
                SetBusy(false);
                return;
            }

            SetBusy(true, "Saving…");
            var entry = await _stock.CreateAsync(request);
            WasSaved = true;
            SetBusy(false);
            DialogService.Info($"Opening stock saved. Ref No: {entry?.RefNo}", Title);
            Saved?.Invoke();
        }
        catch (Exception ex) { SetError(ex.Message); }
    }

    private CreateOpeningStockRequest BuildRequest(StockLocation location, DateTime asOfDate,
                                                   IReadOnlyList<OpeningStockLine> lines) => new()
    {
        ClientRequestId = _clientRequestId,
        LocationType = location.IsWarehouse ? OpeningStockConstants.LocationWarehouse : OpeningStockConstants.LocationStore,
        LocationId = location.Id,
        AsOfDate = asOfDate.ToString(OpeningStockConstants.DateKeyFormat, CultureInfo.InvariantCulture),
        Reason = Reason.Trim(),
        Items = lines.Select(l => new OpeningStockLineRequest
        {
            ProductId = l.ProductId,
            Qty = l.Qty,
            PurchaseRate = l.PurchaseRate,
            Mrp = l.Mrp,
            RetailRate = l.RetailRate,
            WholesaleRate = l.WholesaleRate,
        }).ToList(),
    };
}
