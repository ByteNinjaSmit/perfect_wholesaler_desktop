using System.Windows;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.OpeningStock;
using POS.Client.Views.OpeningStock;

namespace POS.Client.Services;

/// <summary>Opens the opening stock windows, so the inventory screen needs a single dependency.</summary>
public interface IOpeningStockDialogService
{
    /// <summary>New entry, prefilled with the store (null = warehouse). True when stock was saved.</summary>
    bool ShowEntry(string? storeId);

    /// <summary>Posted entries. True when one was cancelled.</summary>
    bool ShowEntries();
}

public sealed class OpeningStockDialogService : IOpeningStockDialogService
{
    private readonly IOpeningStockService _stock;
    private readonly IStockLocationProvider _locations;
    private readonly IOpeningStockExcelImportService _import;
    private readonly IProductService _products;
    private readonly IStoreService _stores;
    private readonly IAuthService _auth;
    private readonly IPermissionService _permissions;
    private readonly ITabularExportService _exporter;

    public OpeningStockDialogService(
        IOpeningStockService stock, IStockLocationProvider locations, IOpeningStockExcelImportService import,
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
        var viewModel = new OpeningStockEntryViewModel(_stock, _locations, _import, _permissions);
        new OpeningStockWindow(viewModel, _products, storeId) { Owner = Application.Current?.MainWindow }.ShowDialog();
        return viewModel.WasSaved;
    }

    public bool ShowEntries()
    {
        var viewModel = new OpeningStockListViewModel(_stock, _locations, _stores, _auth, _permissions, _exporter);
        new OpeningStockEntriesWindow(viewModel) { Owner = Application.Current?.MainWindow }.ShowDialog();
        return viewModel.DataChanged;
    }
}
