using System.Windows;
using System.Windows.Input;
using POS.Client.ViewModels;

namespace POS.Client.Views.Sales;

public partial class SaleReturnWindow : Window
{
    private readonly SaleReturnViewModel _viewModel;

    public SaleReturnWindow(SaleReturnViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        viewModel.ReturnSubmitted += () => Dispatcher.BeginInvoke(Close);
    }

    public void LoadSale(string saleId)
    {
        Loaded += async (_, _) =>
        {
            try
            {
                await _viewModel.LoadSaleCommand.ExecuteAsync(saleId);
            }
            catch { /* handled in VM */ }

            // Focus search box when opening without a pre-selected bill
            if (_viewModel.IsSearchPanelVisible)
                SearchBox?.Focus();
        };
    }

    private void SearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            _ = _viewModel.SearchCommand.ExecuteAsync(null);
            e.Handled = true;
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void CancelButton_Click(object sender, RoutedEventArgs e) => Close();
}
