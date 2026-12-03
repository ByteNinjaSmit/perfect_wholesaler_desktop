using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.Models;
using POS.Client.ViewModels;
using POS.Client.Views.Common.BillDetail;

namespace POS.Client.Views.Purchase;

public partial class PurchaseReturnView : UserControl
{
    private readonly PurchaseReturnViewModel _viewModel;

    public PurchaseReturnView(PurchaseReturnViewModel viewModel)
    {
        InitializeComponent();
        // ↑ / ↓ highlight and Enter pick in the search dropdown(s).
        POS.Client.Helpers.SearchDropdownNav.Attach(RefSearchBox, SearchResultsList);
        _viewModel = viewModel;
        DataContext = viewModel;

        // USB reader chars always land in the bill-find box, whatever has focus.
        POS.Client.Helpers.BarcodeScanCapture.Attach(this, RefSearchBox, () => !viewModel.IsBusy);

        viewModel.FocusSearchRequested += () => Dispatcher.BeginInvoke(() =>
        {
            RefSearchBox.Focus();
            RefSearchBox.SelectAll();
        });

        // Saved bills open in the shared read-only viewer; the editor stays untouched.
        viewModel.ViewBillRequested += document => Dispatcher.BeginInvoke(() =>
            BillDetailWindow.ShowModal(document, this));

        viewModel.PrintRequested += (data, auto) => Dispatcher.BeginInvoke(() =>
        {
            var win = new PurchaseReturnPrintWindow(data, auto) { Owner = Application.Current.MainWindow };
            win.Show();
        });

        Loaded += async (_, _) =>
        {
            try { await viewModel.InitCommand.ExecuteAsync(null); } catch { }
            RefSearchBox.Focus();
        };
    }

    // Push any in-progress cell edit into the bound row before reading the grid.
    private void CommitGridEdits()
    {
        try
        {
            ItemsGrid.CommitEdit(DataGridEditingUnit.Cell, true);
            ItemsGrid.CommitEdit(DataGridEditingUnit.Row, true);
        }
        catch { /* nothing in edit */ }
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !POS.Client.Helpers.ScreenShortcutGuard.AllowReset(this)) { e.Handled = true; return; }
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
            // Close the search popup first; otherwise reset the form.
            if (_viewModel.IsSearchDropdownOpen)
            {
                _viewModel.IsSearchDropdownOpen = false;
            }
            else
            {
                _viewModel.ResetCommand.Execute(null);
            }
            e.Handled = true;
        }
        base.OnPreviewKeyDown(e);
    }

    private async void RefSearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter && e.Key != Key.Return) return;
        e.Handled = true;

        // Enter with a single result → select it directly; otherwise run a fresh search.
        if (_viewModel.IsSearchDropdownOpen && _viewModel.SearchResults.Count > 0)
            await _viewModel.SelectPurchaseCommand.ExecuteAsync(_viewModel.SearchResults[0]);
        else
            await _viewModel.SearchCommand.ExecuteAsync(null);
    }

    private void SearchResultsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox lb && !POS.Client.Helpers.SearchDropdownNav.IsNavigating(lb) && lb.SelectedItem is PurchaseForReturn purchase)
        {
            lb.SelectedItem = null;
            _viewModel.SelectPurchaseCommand.Execute(purchase);
        }
    }
}
