using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;
using POS.Client.Views.Common;
using POS.Client.Views.Sales;

namespace POS.Client.Views.SaleRefund;

/// <summary>Sale Refund (no bill): billing-screen layout and shortcuts identical to Sale Invoice / Sale Return.</summary>
public partial class SaleRefundView : UserControl
{
    private readonly SaleRefundViewModel _viewModel;
    private readonly INavigationService _navigation;

    public SaleRefundView(SaleRefundViewModel viewModel, INavigationService navigation)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _navigation = navigation;
        DataContext = viewModel;

        // ↑ / ↓ highlight and Enter pick in the product dropdown; USB scanner chars land in the search box.
        SearchDropdownNav.Attach(ItemSearchBox, SearchResultsList);
        BarcodeScanCapture.Attach(this, ItemSearchBox, () => !viewModel.IsBusy);

        viewModel.PayoutRequested += settlement =>
        {
            var dialog = new SettlementWindow(settlement, "Pay Refund") { Owner = Window.GetWindow(this) };
            return dialog.ShowDialog() == true;
        };

        viewModel.PrintRequested += (data, auto) => Dispatcher.BeginInvoke(() =>
        {
            var win = new SaleReturnPrintWindow(data, auto, docKey: PrintDocKeys.SaleRefund) { Owner = Application.Current.MainWindow };
            win.Show();
        });

        viewModel.CashSessionGateBlocked += message => Dispatcher.BeginInvoke(() =>
        {
            DialogService.Warning(message, "Cash Session Required");
            _navigation.NavigateTo("Dashboard");
        });

        viewModel.FocusSearchRequested += () => Dispatcher.BeginInvoke(
            () => { ItemSearchBox.Focus(); ItemSearchBox.SelectAll(); },
            System.Windows.Threading.DispatcherPriority.Background);

        // F-key shortcuts must keep working after a dialog closes and focus is outside the form.
        Loaded += (_, _) =>
        {
            _viewModel.StartClock();
            if (Window.GetWindow(this) is { } w) { w.PreviewKeyDown -= HostWindow_PreviewKeyDown; w.PreviewKeyDown += HostWindow_PreviewKeyDown; }
        };
        Unloaded += (_, _) =>
        {
            _viewModel.StopClock();
            if (Window.GetWindow(this) is { } w) w.PreviewKeyDown -= HostWindow_PreviewKeyDown;
        };
        Loaded += async (_, _) =>
        {
            try { await viewModel.InitCommand.ExecuteAsync(null); } catch { }
            ItemSearchBox.Focus();
        };
    }

    private static readonly Key[] ScreenFunctionKeys = { Key.F2, Key.F3, Key.F6, Key.F8 };

    private void HostWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Handled || !IsVisible || IsKeyboardFocusWithin) return;
        if (Array.IndexOf(ScreenFunctionKeys, e.Key) < 0) return;
        OnPreviewKeyDown(e);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !ScreenShortcutGuard.AllowReset(this)) { e.Handled = true; return; }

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
        else if (e.Key == Key.F6) { _viewModel.FocusSearchCommand.Execute(null); e.Handled = true; }
        else if (e.Key == Key.F8) { _viewModel.ClearAllCommand.Execute(null); e.Handled = true; }
        else if (e.Key == Key.Escape)
        {
            if (_viewModel.IsSearchDropdownOpen) { _viewModel.IsSearchDropdownOpen = false; e.Handled = true; }
            else if (ItemsGrid.IsKeyboardFocusWithin) { /* let the grid cancel the in-cell edit; do not reset the form */ }
            else { _viewModel.ResetCommand.Execute(null); e.Handled = true; }
        }
        base.OnPreviewKeyDown(e);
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

    private async void ItemSearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter && e.Key != Key.Return) return;
        e.Handled = true;
        await _viewModel.ScanCommand.ExecuteAsync(null);
    }

    private void SearchResultsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox lb && !SearchDropdownNav.IsNavigating(lb) && lb.SelectedItem is Product product)
        {
            lb.SelectedItem = null;
            _viewModel.AddProductCommand.Execute(product);
        }
    }

    // Enter in the Qty cell jumps to that line's Price; Enter in Price returns to the item search,
    // so a whole refund can be keyed without touching the mouse.
    private void LineBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter && e.Key != Key.Return) return;
        if (sender is not TextBox box) return;
        e.Handled = true;

        if ((box.Tag as string) == "qty")
        {
            if (box.DataContext is SaleRefundLine line
                && ItemsGrid.ItemContainerGenerator.ContainerFromItem(line) is DataGridRow row)
            {
                var rateBox = FindDescendants<TextBox>(row).FirstOrDefault(t => (t.Tag as string) == "rate");
                if (rateBox != null) { rateBox.Focus(); rateBox.SelectAll(); return; }
            }
            box.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
        }
        else
        {
            ItemSearchBox.Focus();
            ItemSearchBox.SelectAll();
        }
    }

    private static IEnumerable<T> FindDescendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T hit) yield return hit;
            foreach (var nested in FindDescendants<T>(child)) yield return nested;
        }
    }
}
