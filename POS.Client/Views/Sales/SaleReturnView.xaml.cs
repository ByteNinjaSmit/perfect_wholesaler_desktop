using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;

namespace POS.Client.Views.Sales;

public partial class SaleReturnView : UserControl
{
    private readonly SaleReturnModuleViewModel _viewModel;
    private readonly ICashBankService _cashBankService;

    public SaleReturnView(SaleReturnModuleViewModel viewModel, ICashBankService cashBankService)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _cashBankService = cashBankService;
        DataContext = viewModel;

        viewModel.CollectDialogRequested += (amount, storeId) =>
        {
            var dlg = new PaymentSplitDialog(amount, triggerPrint: false, cashBankService: _cashBankService,
                storeId: storeId, billType: "Cash")
            { Owner = Window.GetWindow(this) };
            return dlg.ShowDialog() == true ? dlg.Result : null;
        };

        viewModel.RefundDialogRequested += (amount, storeId) =>
        {
            var dlg = new RefundAccountDialog(amount, _cashBankService, storeId)
            { Owner = Window.GetWindow(this) };
            return dlg.ShowDialog() == true ? dlg.Result : null;
        };

        viewModel.FocusSearchRequested += () => Dispatcher.BeginInvoke(() => { RefSearchBox.Focus(); RefSearchBox.SelectAll(); });

        viewModel.FocusExchangeRequested += () => Dispatcher.BeginInvoke(
            () => { ExchangeSearchBox.Focus(); ExchangeSearchBox.SelectAll(); },
            System.Windows.Threading.DispatcherPriority.Background);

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
        // Alt-combos arrive as Key.System with the real key in e.SystemKey.
        bool alt = (Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt;
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;

        if (alt && key == Key.R)        { _viewModel.SetRefundModeCommand.Execute(null);   e.Handled = true; }
        else if (alt && key == Key.E)   { _viewModel.SetExchangeModeCommand.Execute(null);  e.Handled = true; }
        else if (key == Key.F2)
        {
            CommitGridEdits();
            _ = _viewModel.SaveCommand.ExecuteAsync(null);
            e.Handled = true;
        }
        else if (key == Key.F3)
        {
            CommitGridEdits();
            _ = _viewModel.SaveAndPrintCommand.ExecuteAsync(null);
            e.Handled = true;
        }
        else if (key == Key.F4)   { _viewModel.ToggleModeCommand.Execute(null);         e.Handled = true; }
        else if (key == Key.F6)   { _viewModel.FocusBillSearchCommand.Execute(null);    e.Handled = true; }
        else if (key == Key.F7)   { CommitGridEdits(); _viewModel.SelectAllCommand.Execute(null); e.Handled = true; }
        else if (key == Key.F8)   { CommitGridEdits(); _viewModel.ClearAllCommand.Execute(null);  e.Handled = true; }
        else if (key == Key.F9)   { _viewModel.CycleSettlementCommand.Execute(null);     e.Handled = true; }
        else if (key == Key.F10)  { _viewModel.FocusExchangeSearchCommand.Execute(null); e.Handled = true; }
        else if (key == Key.Escape)
        {
            if (_viewModel.IsSearchDropdownOpen) { _viewModel.IsSearchDropdownOpen = false; e.Handled = true; }
            else if (_viewModel.IsExchangeDropdownOpen) { _viewModel.IsExchangeDropdownOpen = false; e.Handled = true; }
            else if (ItemsGrid.IsKeyboardFocusWithin)
            {
                // Editing a qty cell — let the DataGrid cancel the in-cell edit;
                // do NOT reset the whole form.
            }
            else { _viewModel.ResetCommand.Execute(null); e.Handled = true; }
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
