using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;
using POS.Client.Views.Common.BillDetail;
using POS.Client.Helpers.BillDetail;

namespace POS.Client.Views.Sales;

public partial class SaleReturnView : UserControl
{
    private readonly SaleReturnModuleViewModel _viewModel;
    private readonly ICashBankService _cashBankService;
    private readonly INavigationService _navigation;
    private readonly IBillingLookupCache _lookupCache;

    public SaleReturnView(SaleReturnModuleViewModel viewModel, ICashBankService cashBankService, INavigationService navigation,
        IBillingLookupCache lookupCache)
    {
        InitializeComponent();
        // ↑ / ↓ highlight and Enter pick in the search dropdown(s).
        POS.Client.Helpers.SearchDropdownNav.Attach(RefSearchBox, SearchResultsList);
        POS.Client.Helpers.SearchDropdownNav.Attach(ExchangeSearchBox, ExchangeResultsList);
        _viewModel = viewModel;
        _cashBankService = cashBankService;
        _navigation = navigation;
        _lookupCache = lookupCache;
        DataContext = viewModel;

        // USB reader chars land in the exchange scan box (when shown), else the bill-find box.
        POS.Client.Helpers.BarcodeScanCapture.Attach(this, ExchangeSearchBox, () => !viewModel.IsBusy);
        POS.Client.Helpers.BarcodeScanCapture.Attach(this, RefSearchBox, () => !viewModel.IsBusy && !ExchangeSearchBox.IsVisible);

        // Daily cash-session gate — no session opened today (or a stale one still
        // open) for the scoped store: warn and bounce to the dashboard.
        viewModel.CashSessionGateBlocked += message => Dispatcher.BeginInvoke(() =>
        {
            DialogService.Warning(message, "Cash Session Required");
            _navigation.NavigateTo("Dashboard");
        });

        viewModel.CollectDialogRequested += (amount, storeId) =>
        {
            var dlg = new PaymentSplitDialog(amount, triggerPrint: false, cashBankService: _cashBankService,
                storeId: storeId, billType: "Cash", accountLoader: _lookupCache.GetDepositAccountsAsync)
            { Owner = Window.GetWindow(this) };
            return dlg.ShowDialog() == true ? dlg.Result : null;
        };

        viewModel.RefundDialogRequested += (amount, storeId) =>
        {
            var dlg = new RefundAccountDialog(amount, _cashBankService, storeId,
                viewModel.CustomerName, viewModel.CustomerMobile,
                accountLoader: _lookupCache.GetDepositAccountsAsync)
            { Owner = Window.GetWindow(this) };
            return dlg.ShowDialog() == true ? dlg.Result : null;
        };

        viewModel.CustomerCaptureRequested += request =>
        {
            var dlg = new CustomerCaptureDialog(request) { Owner = Window.GetWindow(this) };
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

        // Saved returns open in the shared read-only bill viewer.
        viewModel.ViewReturnRequested += (detail) => Dispatcher.BeginInvoke(() =>
            BillDetailWindow.ShowModal(SaleReturnBillDetailMapper.From(detail), this));

        // F-key shortcuts must work even when focus left the form (after a dialog closes,
        // a click on the header…): listen on the host window while this screen is shown.
        Loaded   += (_, _) => { if (Window.GetWindow(this) is { } w) { w.PreviewKeyDown -= HostWindow_PreviewKeyDown; w.PreviewKeyDown += HostWindow_PreviewKeyDown; } };
        Unloaded += (_, _) => { if (Window.GetWindow(this) is { } w) w.PreviewKeyDown -= HostWindow_PreviewKeyDown; };

        Loaded += async (_, _) =>
        {
            try { await viewModel.InitCommand.ExecuteAsync(null); } catch { }
            RefSearchBox.Focus();
        };
    }

    // Enter inside a Return-Qty cell commits and jumps to the next line's qty box
    // so a whole bill can be keyed without touching the mouse.
    private void ReturnQtyBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter && e.Key != Key.Return) return;
        if (sender is not TextBox box) return;
        e.Handled = true;

        var lines = _viewModel.ReturnLines;
        if (box.DataContext is not SaleReturnLine current) return;

        int idx = lines.IndexOf(current);
        if (idx < 0 || idx + 1 >= lines.Count) { box.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)); return; }

        var next = lines[idx + 1];
        ItemsGrid.SelectedItem = next;
        ItemsGrid.ScrollIntoView(next);

        Dispatcher.BeginInvoke(() =>
        {
            if (ItemsGrid.ItemContainerGenerator.ContainerFromItem(next) is DataGridRow row &&
                FindDescendant<TextBox>(row) is { } nextBox)
            {
                nextBox.Focus();
                nextBox.SelectAll();
            }
        }, System.Windows.Threading.DispatcherPriority.Background);
    }

    private static T? FindDescendant<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T hit) return hit;
            if (FindDescendant<T>(child) is { } nested) return nested;
        }
        return null;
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

    private static readonly Key[] ScreenFunctionKeys = { Key.F2, Key.F3, Key.F4, Key.F6, Key.F7, Key.F8, Key.F10 };

    /// <summary>Forwards F-key shortcuts when keyboard focus is outside this screen.</summary>
    private void HostWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Handled || !IsVisible || IsKeyboardFocusWithin) return; // inside: OnPreviewKeyDown runs natively
        if (Array.IndexOf(ScreenFunctionKeys, e.Key) < 0) return;
        OnPreviewKeyDown(e);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        // Alt-combos arrive as Key.System with the real key in e.SystemKey.
        bool alt = (Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt;
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Escape && !POS.Client.Helpers.ScreenShortcutGuard.AllowReset(this)) { e.Handled = true; return; }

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
        if (sender is ListBox lb && !POS.Client.Helpers.SearchDropdownNav.IsNavigating(lb) && lb.SelectedItem is EligibleSale sale)
        {
            lb.SelectedItem = null;
            _viewModel.SelectSaleCommand.Execute(sale);
        }
    }

    private async void ExchangeSearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter && e.Key != Key.Return) return;
        e.Handled = true;
        await _viewModel.ScanExchangeCommand.ExecuteAsync(null);
    }

    private void ExchangeResultsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox lb && !POS.Client.Helpers.SearchDropdownNav.IsNavigating(lb) && lb.SelectedItem is Product product)
        {
            lb.SelectedItem = null;
            _viewModel.AddExchangeProductCommand.Execute(product);
        }
    }
}
