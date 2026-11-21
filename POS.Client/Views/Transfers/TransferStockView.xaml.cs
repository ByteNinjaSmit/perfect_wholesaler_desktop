using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using POS.Client.Controls;
using POS.Client.ViewModels;

namespace POS.Client.Views.Transfers;

public partial class TransferStockView : UserControl
{
    private readonly TransferStockViewModel _viewModel;

    public TransferStockView(TransferStockViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        // USB reader chars always land in the warehouse stock search box.
        POS.Client.Helpers.BarcodeScanCapture.Attach(this, ProductSearchBox, () => !viewModel.IsBusy);

        Loaded += async (_, _) => await _viewModel.InitCommand.ExecuteAsync(null);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);

        // F2 = Save Transfer (overrides the global "new sale" shortcut on this screen).
        if (e.Key == Key.F2)
        {
            if (_viewModel.SaveTransferCommand.CanExecute(null))
                _viewModel.SaveTransferCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter && ProductSearchBox.IsKeyboardFocusWithin)
        {
            _viewModel.SearchProductsCommand.Execute(null);
            e.Handled = true;
        }
    }

    // First click lands the caret in the Qty box and selects it — no second click.
    private void QtyBox_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is NumericTextBox box && !box.IsKeyboardFocusWithin)
        {
            box.Focus();
            box.SelectAll();
            e.Handled = true;
        }
    }

    // Any time the box gains focus (tab, Enter-nav), select all for fast overwrite.
    private void QtyBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is NumericTextBox box) box.SelectAll();
    }

    // ── Cart Qty keyboard shortcuts ─────────────────────────────────────
    // The Qty cell hosts an always-on NumericTextBox, so editing is just
    // "click + type". These shortcuts add quick adjust / navigate / remove.

    private void CartGrid_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var inQtyBox = Keyboard.FocusedElement as NumericTextBox;
        var line = (inQtyBox?.DataContext
                    ?? CartGrid.SelectedItem) as TransferCartLine;

        switch (e.Key)
        {
            // Enter inside a Qty box → jump down to the next row's Qty box.
            case Key.Enter:
                if (inQtyBox != null)
                {
                    FocusQtyBoxAt(_viewModel.Cart.IndexOf(line!) + 1);
                    e.Handled = true;
                }
                break;

            // +/- adjust qty (works whether or not the box has focus).
            case Key.Add:
            case Key.OemPlus:
                if (line != null) { AdjustQty(line, +1); e.Handled = true; }
                break;
            case Key.Subtract:
            case Key.OemMinus:
                if (line != null) { AdjustQty(line, -1); e.Handled = true; }
                break;

            // Delete removes the row — only when not typing in the Qty box.
            case Key.Delete:
                if (inQtyBox == null && line != null)
                {
                    _viewModel.RemoveFromCartCommand.Execute(line);
                    e.Handled = true;
                }
                break;
        }
    }

    private static void AdjustQty(TransferCartLine line, decimal delta)
    {
        var next = line.Qty + delta;
        if (next < 1) next = 1;
        if (next > line.AvailableQty) next = line.AvailableQty;
        line.Qty = next;
    }

    // Move keyboard focus to the Qty editor of the row at the given index.
    private void FocusQtyBoxAt(int index)
    {
        if (index < 0 || index >= CartGrid.Items.Count) return;

        CartGrid.SelectedIndex = index;
        CartGrid.ScrollIntoView(CartGrid.Items[index]);
        CartGrid.UpdateLayout();

        if (CartGrid.ItemContainerGenerator.ContainerFromIndex(index) is DataGridRow row
            && FindVisualChild<NumericTextBox>(row) is { } box)
        {
            box.Focus();
            box.SelectAll();
        }
    }

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T typed) return typed;
            if (FindVisualChild<T>(child) is { } nested) return nested;
        }
        return null;
    }
}
