using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;
using POS.Client.Views.Common;
using POS.Client.Views.Common.BillDetail;
using POS.Client.Views.Purchase;
using POS.Client.Views.Sales;

namespace POS.Client.Views.FranchiseSales;

public partial class FranchiseSalesView : UserControl
{
    private readonly FranchiseSalesViewModel _viewModel;
    private readonly IProductService         _productService;
    private readonly IServiceProvider        _serviceProvider;

    // Count of child windows (modal dialogs + modeless print previews) currently open.
    // While any are open the main screen ignores shortcuts / entry keys so the user
    // can't drive the background window "behind" an open dialog and crash the flow.
    private int _openChildWindows;
    private bool AnyChildOpen => _openChildWindows > 0;

    public FranchiseSalesView(FranchiseSalesViewModel viewModel, IProductService productService, IServiceProvider serviceProvider)
    {
        InitializeComponent();
        // ↑ / ↓ highlight and Enter pick in the search dropdown(s).
        POS.Client.Helpers.SearchDropdownNav.Attach(BarcodeBox, SearchResultsList);
        _viewModel       = viewModel;
        _productService  = productService;
        _serviceProvider = serviceProvider;
        DataContext      = viewModel;

        // USB reader chars always land in the barcode box, whatever has focus.
        POS.Client.Helpers.BarcodeScanCapture.Attach(this, BarcodeBox, () => !viewModel.IsBusy);

        viewModel.FocusBarcodeRequested += () => Dispatcher.BeginInvoke(() => { BarcodeBox.Focus(); BarcodeBox.SelectAll(); });
        viewModel.ProductNotFound += msg => Dispatcher.BeginInvoke(() => POS.Client.Helpers.InlineHint.Show(BarcodeBox, msg));
        viewModel.FocusQtyRequested     += () => Dispatcher.BeginInvoke(() => { EntryQtyBox.Focus();  EntryQtyBox.SelectAll();  });
        viewModel.FocusRateRequested    += () => Dispatcher.BeginInvoke(() => { EntryRateBox.Focus(); EntryRateBox.SelectAll(); });
        // After save / reprint: let the user pick Sale (warehouse) and/or Purchase (store) copies.
        viewModel.PrintOptionsRequested += (sale, purchase) => Dispatcher.BeginInvoke(() =>
        {
            var dialog = new FranchisePrintChoiceWindow();
            if (ShowOwnedDialog(dialog) != true) return;

            if (dialog.PrintSale)     RunSalePrint(sale);
            if (dialog.PrintPurchase) ShowOwnedPreview(new PurchaseInvoicePrintWindow(purchase, autoPrint: true, template: PrintTemplateSettings.FranchisePurchase, docKey: POS.Client.Constants.PrintDocKeys.FranchisePurchase));
        });

        // Saved bills open in the shared read-only viewer; only held drafts load into the form.
        viewModel.ViewBillRequested += document => Dispatcher.BeginInvoke(() =>
            ShowOwnedDialog(new BillDetailWindow(document)));

        viewModel.ShowPaymentSplitDialog += (grandTotal, triggerPrint) =>
        {
            var cashBankService = _serviceProvider.GetService<ICashBankService>();
            // Franchise sale settles into the central (warehouse) account — no store scope.
            var dialog = new PaymentSplitDialog(grandTotal, triggerPrint, cashBankService, null,
                billType: viewModel.BillType);
            return ShowOwnedDialog(dialog) == true ? dialog.Result : null;
        };

        viewModel.BatchSelectRequested += OnBatchSelectRequested;

        Loaded += async (_, _) =>
        {
            try { await viewModel.InitCommand.ExecuteAsync(null); } catch { }
            BarcodeBox.Focus();
        };
    }

    // ESC = reset   F2 = save   F3 = save + print   F4 = hold   Alt+D = line discount
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !POS.Client.Helpers.ScreenShortcutGuard.AllowReset(this)) { e.Handled = true; return; }
        // A dialog/preview is open — swallow main-screen shortcuts so the user can't
        // drive the background window "behind" the open window.
        if (AnyChildOpen) { e.Handled = true; return; }

        if (e.Key == Key.Escape)
        {
            _ = _viewModel.ConfirmResetBillCommand.ExecuteAsync(null);
            e.Handled = true;
        }
        else if (e.Key == Key.F2)
        {
            _ = _viewModel.SaveCommand.ExecuteAsync(null);
            e.Handled = true;
        }
        else if (e.Key == Key.F3)
        {
            _ = _viewModel.SaveAndPrintCommand.ExecuteAsync(null);
            e.Handled = true;
        }
        else if (e.Key == Key.F4)
        {
            _ = _viewModel.HoldBillCommand.ExecuteAsync(null);
            e.Handled = true;
        }
        else if ((e.Key == Key.D || e.SystemKey == Key.D) && e.KeyboardDevice.Modifiers == ModifierKeys.Alt)
        {
            LineDiscPercentBox.Focus();
            LineDiscPercentBox.SelectAll();
            e.Handled = true;
        }
        base.OnPreviewKeyDown(e);
    }

    private async void BarcodeBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (AnyChildOpen) { e.Handled = true; return; }
        if (e.Key == Key.Enter || e.Key == Key.Return)
        {
            await _viewModel.SearchProductCommand.ExecuteAsync(null);
            e.Handled = true;
        }
    }

    private void EntryMrpBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        EntryQtyBox.Focus();
        EntryQtyBox.SelectAll();
        e.Handled = true;
    }

    private void EntryQtyBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        EntryRateBox.Focus();
        EntryRateBox.SelectAll();
        e.Handled = true;
    }

    private void EntryRateBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (AnyChildOpen) { e.Handled = true; return; }
        if (e.Key != Key.Enter) return;
        CommitTextBox(sender);   // push the just-typed value before reading it
        _viewModel.AddProductCommand.Execute(null);
        e.Handled = true;
    }

    private void EntryField_AddOnEnter(object sender, KeyEventArgs e)
    {
        if (AnyChildOpen) { e.Handled = true; return; }
        if (e.Key != Key.Enter) return;
        CommitTextBox(sender);   // push the just-typed value before reading it
        _viewModel.AddProductCommand.Execute(null);
        e.Handled = true;
    }

    // Entry TextBoxes bind with the default LostFocus trigger, so a value typed and
    // confirmed with Enter (no focus change) never reaches the ViewModel. Force the
    // binding to commit before the command reads it.
    private static void CommitTextBox(object sender)
    {
        if (sender is TextBox tb)
            tb.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
    }

    private void SearchResultsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox lb && !POS.Client.Helpers.SearchDropdownNav.IsNavigating(lb) && lb.SelectedItem is InventoryItem lookup)
        {
            lb.SelectedItem = null;
            _viewModel.SelectSearchResultCommand.Execute(lookup);
            BarcodeBox.Focus();
        }
    }

    // "Add New" → quick-create product modal. Newly created items still need
    // warehouse stock (via Purchase/Transfer) before they can be sold.
    private void AddNewProduct_Click(object sender, RoutedEventArgs e)
    {
        if (AnyChildOpen) return;
        var dialog = new QuickAddProductWindow(_productService);
        if (ShowOwnedDialog(dialog) == true && dialog.CreatedProduct != null)
        {
            MessageBox.Show(
                $"Product \"{dialog.CreatedProduct.Name}\" created. Add warehouse stock (Purchase / Transfer) before selling it.",
                "Product Created", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        BarcodeBox.Focus();
    }

    private void RunSalePrint(SalesPrintData data)
    {
        int copies = Math.Max(1, data.PrintCount);
        for (int i = 0; i < copies; i++)
            ShowOwnedPreview(new SalesInvoicePrintWindow(data, autoPrint: true, template: PrintTemplateSettings.FranchiseSale, docKey: POS.Client.Constants.PrintDocKeys.FranchiseSale));
    }

    // ── Safe window helpers ──────────────────────────────────────────────
    // Resolve a live owner so the child stays on top, track the open count so the
    // background screen ignores input, and swallow any window error into a message
    // instead of crashing the app.

    private Window? OwnerWindow()
    {
        var w = Window.GetWindow(this);
        return (w != null && w.IsLoaded) ? w : null;
    }

    /// <summary>Show a modal dialog owned by this screen; returns its DialogResult.</summary>
    private bool? ShowOwnedDialog(Window dialog)
    {
        var owner = OwnerWindow();
        if (owner != null) dialog.Owner = owner;
        _openChildWindows++;
        try
        {
            return dialog.ShowDialog();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not open window: {ex.Message}", "Error",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return null;
        }
        finally
        {
            _openChildWindows--;
        }
    }

    /// <summary>Show a modeless preview owned by this screen; the count drops when it closes.</summary>
    private void ShowOwnedPreview(Window preview)
    {
        var owner = OwnerWindow();
        if (owner != null) preview.Owner = owner;
        _openChildWindows++;
        preview.Closed += (_, _) => { if (_openChildWindows > 0) _openChildWindows--; };
        try
        {
            preview.Show();
        }
        catch (Exception ex)
        {
            if (_openChildWindows > 0) _openChildWindows--;
            MessageBox.Show($"Could not open print preview: {ex.Message}", "Error",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    // A grid cell was edited — recompute that row once the new value has committed to the source.
    private void InvoiceGrid_CellEditEnding(object? sender, DataGridCellEditEndingEventArgs e)
    {
        if (e.EditAction != DataGridEditAction.Commit) return;
        if (e.Row?.Item is not SaleInvoiceItem item) return;

        string header = e.Column?.Header?.ToString() ?? string.Empty;
        // Defer: the edited TextBox value commits to the bound property after this event returns.
        Dispatcher.BeginInvoke(new Action(() => _viewModel.RecalcEditedRow(item, header)),
                               DispatcherPriority.Background);
    }

    private void EditQtyLink_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        => _viewModel.EditSelectedQtyCommand.Execute(null);

    private void EditRateLink_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        => _viewModel.EditSelectedRateCommand.Execute(null);

    // Fired by the VM after a product is resolved; warehouse batches → storeId null.
    private async void OnBatchSelectRequested(string productId, string productName, string? storeId, bool isWholesale)
    {
        List<InventoryBatch> batches;
        try
        {
            batches = await _productService.GetProductBatchesAsync(productId, storeId);
        }
        catch
        {
            _viewModel.AddProductFifo();
            BarcodeBox.Focus();
            return;
        }

        if (batches.Count == 0)
        {
            _viewModel.AddProductFifo();
            BarcodeBox.Focus();
            return;
        }

        if (batches.Count == 1)
        {
            _viewModel.AddProductWithBatch(batches[0]);
            BarcodeBox.Focus();
            return;
        }

        var dialog = new BatchSelectDialog(productName, batches, isWholesale, showWholesaleRate: true);

        bool ok = ShowOwnedDialog(dialog) == true;
        if (ok && dialog.SelectedBatch != null)
            _viewModel.AddProductWithBatch(dialog.SelectedBatch);
        else if (ok && dialog.UseFifo)
            _viewModel.AddProductFifo();
        // Esc / close (ok == false) → cancelled: add nothing.

        BarcodeBox.Focus();
        BarcodeBox.SelectAll();
    }
}
