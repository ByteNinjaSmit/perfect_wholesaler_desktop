using System.Windows;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.StockReduction;
using POS.Client.Views.StockReduction;

namespace POS.Client.Services;

/// <summary>Opens the stock reduction windows, so the inventory screen needs a single dependency.</summary>
public interface IStockReductionDialogService
{
    /// <summary>New entry, prefilled with the store (null = warehouse). True when stock was removed.</summary>
    bool ShowEntry(string? storeId);

    /// <summary>Posted entries. True when one was cancelled.</summary>
    bool ShowEntries();
}

public sealed class StockReductionDialogService : IStockReductionDialogService
{
    private readonly IStockReductionService _stock;
    private readonly IStockLocationProvider _locations;
    private readonly IStockReductionExcelImportService _import;
    private readonly IProductService _products;
    private readonly IStoreService _stores;
    private readonly IAuthService _auth;
    private readonly IPermissionService _permissions;
    private readonly ITabularExportService _exporter;

    public StockReductionDialogService(
        IStockReductionService stock, IStockLocationProvider locations, IStockReductionExcelImportService import,
        IProductService products, IStoreService stores, IAuthService auth, IPermissionService permissions,
        ITabularExportService exporter)
    {
        _stock = stock;
        _locations = locations;
        _import = import;
        _products = products;
        _stores = stores;
        _auth = auth;
        _permissions = permissions;
        _exporter = exporter;
    }

    public bool ShowEntry(string? storeId)
    {
        var viewModel = new StockReductionEntryViewModel(_stock, _locations, _import, _permissions);
        new StockReductionWindow(viewModel, _products, storeId) { Owner = Application.Current?.MainWindow }.ShowDialog();
        return viewModel.WasSaved;
    }

    public bool ShowEntries()
    {
        var viewModel = new StockReductionListViewModel(_stock, _locations, _stores, _auth, _permissions, _exporter);
        new StockReductionEntriesWindow(viewModel) { Owner = Application.Current?.MainWindow }.ShowDialog();
        return viewModel.DataChanged;
    }
}
