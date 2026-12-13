using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using POS.Client.Constants;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.OpeningStock;

namespace POS.Client.Views.OpeningStock;

/// <summary>New opening stock entry. All rules live in <see cref="OpeningStockEntryViewModel"/>.</summary>
public partial class OpeningStockWindow : Window
{
    private readonly OpeningStockEntryViewModel _viewModel;

    public OpeningStockWindow(OpeningStockEntryViewModel viewModel, IProductService products, string? storeId)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        Search.ProductService = products;
        Search.ProductPicked += viewModel.AddProduct;
        viewModel.Saved += Close;
        Loaded += async (_, _) => await viewModel.LoadAsync(storeId);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        // Commit an in-progress cell edit so a just-typed value is not lost.
        LinesGrid.CommitEdit(DataGridEditingUnit.Row, true);
        _viewModel.SaveCommand.Execute(null);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (_viewModel.WasSaved) return;

        if (_viewModel.IsBusy)
            e.Cancel = true;
        else if (_viewModel.LineCount > 0
                 && !DialogService.Confirm("Discard the unsaved opening stock lines?", OpeningStockConstants.Title))
            e.Cancel = true;
    }
}
