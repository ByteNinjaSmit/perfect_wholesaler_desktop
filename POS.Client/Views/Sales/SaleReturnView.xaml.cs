using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.Models;
using POS.Client.ViewModels;

namespace POS.Client.Views.Sales;

public partial class SaleReturnView : UserControl
{
    private readonly SaleReturnModuleViewModel _viewModel;

    public SaleReturnView(SaleReturnModuleViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        viewModel.FocusSearchRequested += () => Dispatcher.BeginInvoke(() => { RefSearchBox.Focus(); RefSearchBox.SelectAll(); });

        viewModel.PrintRequested += (data, auto) => Dispatcher.BeginInvoke(() =>
        {
            var win = new SaleReturnPrintWindow(data, auto) { Owner = Application.Current.MainWindow };
            win.Show();
        });

        viewModel.ViewReturnRequested += (detail) => Dispatcher.BeginInvoke(() =>
        {
            var win = new SaleReturnViewWindow(detail) { Owner = Application.Current.MainWindow };
            win.ShowDialog();
        });

        Loaded += async (_, _) =>
        {
            try { await viewModel.InitCommand.ExecuteAsync(null); } catch { }
            RefSearchBox.Focus();
        };
    }

    private void CommitGridEdits()
    {
        try
        {
            ItemsGrid.CommitEdit(DataGridEditingUnit.Cell, true);
            ItemsGrid.CommitEdit(DataGridEditingUnit.Row, true);
        }
        catch { }
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.F2)
        {
            CommitGridEdits();
            _ = _viewModel.SaveCommand.ExecuteAsync(null);
            e.Handled = true;
        }
        else if (e.Key == Key.F3)
        {
            CommitGridEdits();
            _ = _viewModel.SaveAndPrintCommand.ExecuteAsync(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            if (_viewModel.IsSearchDropdownOpen) _viewModel.IsSearchDropdownOpen = false;
            else if (_viewModel.IsExchangeDropdownOpen) _viewModel.IsExchangeDropdownOpen = false;
            else _viewModel.ResetCommand.Execute(null);
            e.Handled = true;
        }
        base.OnPreviewKeyDown(e);
    }

    private async void RefSearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter && e.Key != Key.Return) return;
        e.Handled = true;
        if (_viewModel.IsSearchDropdownOpen && _viewModel.SearchResults.Count > 0)
            await _viewModel.SelectSaleCommand.ExecuteAsync(_viewModel.SearchResults[0]);
        else
            await _viewModel.SearchCommand.ExecuteAsync(null);
    }

    private void SearchResultsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox lb && lb.SelectedItem is EligibleSale sale)
        {
            lb.SelectedItem = null;
            _viewModel.SelectSaleCommand.Execute(sale);
        }
    }

    private void ExchangeSearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter && e.Key != Key.Return) return;
        e.Handled = true;
        if (_viewModel.IsExchangeDropdownOpen && _viewModel.ExchangeSearchResults.Count > 0)
            _viewModel.AddExchangeProductCommand.Execute(_viewModel.ExchangeSearchResults[0]);
    }

    private void ExchangeResultsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox lb && lb.SelectedItem is Product product)
        {
            lb.SelectedItem = null;
            _viewModel.AddExchangeProductCommand.Execute(product);
        }
    }
}
