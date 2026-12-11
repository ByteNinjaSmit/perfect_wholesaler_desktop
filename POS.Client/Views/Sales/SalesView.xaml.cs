using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;
using POS.Client.Views.Common.BillDetail;

namespace POS.Client.Views.Sales;

public partial class SalesView : UserControl
{
    private readonly SalesViewModel  _viewModel;
    private readonly IProductService _productService;
    private readonly IServiceProvider _serviceProvider;

    public SalesView(SalesViewModel viewModel, IProductService productService, IServiceProvider serviceProvider)
    {
        InitializeComponent();
        // ↑ / ↓ highlight and Enter pick in the search dropdown(s).
        POS.Client.Helpers.SearchDropdownNav.Attach(BarcodeBox, SearchResultsList);
        _viewModel        = viewModel;
        _productService   = productService;
        _serviceProvider  = serviceProvider;
        DataContext       = viewModel;

        // USB reader chars always land in the barcode box, whatever has focus.
        POS.Client.Helpers.BarcodeScanCapture.Attach(this, BarcodeBox, () => !viewModel.IsBusy);
        // A reader burst adds the item as soon as the code is complete — no Enter, no dropdown.
        POS.Client.Helpers.ScanAutoSubmit.Attach(BarcodeBox, viewModel.BeginBarcodeScan, viewModel.AddScannedBarcodeAsync);

        viewModel.FocusBarcodeRequested += () => Dispatcher.BeginInvoke(() => { BarcodeBox.Focus(); BarcodeBox.SelectAll(); });
        viewModel.ProductNotFound += msg => Dispatcher.BeginInvoke(() => POS.Client.Helpers.InlineHint.Show(BarcodeBox, msg));
        viewModel.FocusQtyRequested     += () => Dispatcher.BeginInvoke(() => { EntryQtyBox.Focus();  EntryQtyBox.SelectAll();  });
        viewModel.FocusRateRequested    += () => Dispatcher.BeginInvoke(() => { EntryRateBox.Focus(); EntryRateBox.SelectAll(); });
        viewModel.PrintRequested += data => Dispatcher.BeginInvoke(() =>
        {
            int copies = Math.Max(1, data.PrintCount);
            for (int i = 0; i < copies; i++)
                new SalesInvoicePrintWindow(data, autoPrint: true,
                    template: viewModel.IsWarehouseMode ? POS.Client.Helpers.PrintTemplateSettings.WarehouseSale : null,
                    docKey: viewModel.IsWarehouseMode ? POS.Client.Constants.PrintDocKeys.WarehouseSale : null).Show();
        });

        // Saved bills open in the shared read-only viewer; the editor stays untouched.
        viewModel.ViewBillRequested += document => Dispatcher.BeginInvoke(() =>
            BillDetailWindow.ShowModal(document, this));

        viewModel.ShowPaymentSplitDialog += (grandTotal, triggerPrint) =>
        {
            var cashBankService = _serviceProvider.GetService<ICashBankService>();
            // Accounts through the offline billing cache (slow / no internet → last known list).
            var lookupCache = _serviceProvider.GetService<IBillingLookupCache>();
            var profile = viewModel.Profile;
            // Retail: accounts of the selected store. Warehouse: company level (null scope) and only
            // company accounts — warehouse money never lands in a store drawer.
            var accountScopeId = profile.Location.ScopeStoreId(viewModel.SelectedStore?.Id);
            var dialog = new PaymentSplitDialog(grandTotal, triggerPrint, cashBankService, accountScopeId,
                billType: viewModel.BillType,
                prefill: viewModel.CurrentTenderPrefill,
                accountLoader: lookupCache == null ? null : async scope => profile.FilterAccounts(await lookupCache.GetDepositAccountsAsync(scope)))
            {
                Owner = Window.GetWindow(this),
            };
            return dialog.ShowDialog() == true ? dialog.Result : null;
        };

        viewModel.BatchSelectRequested  += OnBatchSelectRequested;

        // A failed customer rule (Warehouse Selling) puts the cursor on the offending field.
        viewModel.FocusCustomerRequested += field => Dispatcher.BeginInvoke(() =>
        {
            var box = field == POS.Client.Helpers.CustomerField.Mobile ? MobileBox : CustomerEnglishBox;
            box.Focus();
            box.SelectAll();
        });

        viewModel.SaleReturnRequested += OnSaleReturnRequested;

        // Daily cash-session gate — no session opened today (or a stale one still
        // open) for the store: warn and bounce back to the dashboard so the
        // invoice never opens.
        viewModel.CashSessionGateBlocked += message => Dispatcher.BeginInvoke(() =>
        {
            DialogService.Warning(message, "Cash Session Required");
            _serviceProvider.GetService<INavigationService>()?.NavigateTo("Dashboard");
        });

        Loaded += async (_, _) =>
        {
            try { await viewModel.InitCommand.ExecuteAsync(null); } catch { }
            BarcodeBox.Focus();
        };
    }

    // ── Global shortcuts ──────────────────────────────────────────────
    // ESC = reset   F2 = save   F3 = save + print   Alt+D = line discount
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !POS.Client.Helpers.ScreenShortcutGuard.AllowReset(this)) { e.Handled = true; return; }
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
        else if (e.Key == Key.F6 && _viewModel.ShowSalesman)
        {
            SalesmanCodeBox.Focus();
            SalesmanCodeBox.SelectAll();
            e.Handled = true;
        }
        else if (TryGetEditShortcut(e, out var editQty))
        {
            // "*" = Edit Qty, "+" = Edit Rate of the selected (else last) line — as the links advertise.
            if (editQty) _viewModel.EditSelectedQtyCommand.Execute(null);
            else _viewModel.EditSelectedRateCommand.Execute(null);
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

    // "*" / "+" (numpad or shifted main keys) edit the selected line — but only while the cursor is
    // in the empty scan box or outside a text box, so they never swallow a typed character.
    private bool TryGetEditShortcut(KeyEventArgs e, out bool editQty)
    {
        var shift = (e.KeyboardDevice.Modifiers & ModifierKeys.Shift) != 0;
        bool star = e.Key == Key.Multiply || (shift && e.Key == Key.D8);
        bool plus = e.Key == Key.Add || (shift && e.Key == Key.OemPlus);
        editQty = star;
        if (!star && !plus) return false;

        var focused = Keyboard.FocusedElement;
        if (focused is TextBox tb && !(ReferenceEquals(tb, BarcodeBox) && string.IsNullOrEmpty(tb.Text))) return false;
        return _viewModel.InvoiceItems.Count > 0;
    }

    // ── Customer field Enter navigation ───────────────────────────────
    // English Name → Marathi Name → Address → Mobile → Aadhar → GSTIN → Barcode
    private void CustomerField_EnterNext(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;

        if      (sender == CustomerEnglishBox) FocusNext(CustomerMarathiBox);
        else if (sender == CustomerMarathiBox) FocusNext(CustomerAddressBox);
        else if (sender == CustomerAddressBox) FocusNext(MobileBox);
        else if (sender == MobileBox)          FocusNext(CustomerAadharBox);
        else if (sender == CustomerAadharBox)  FocusNext(CustomerGstinBox);
        else if (sender == CustomerGstinBox)   BarcodeBox.Focus();
    }

    private static void FocusNext(TextBox box)
    {
        box.Focus();
        box.SelectAll();
    }

    // ── Barcode box ──────────────────────────────────────────────────
    private async void BarcodeBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter || e.Key == Key.Return)
        {
            await _viewModel.SearchProductCommand.ExecuteAsync(null);
            e.Handled = true;
        }
    }

    // ── Salesman code — resolve to name on Enter / focus loss ─────────
    private void SalesmanCodeBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter && e.Key != Key.Return) return;
        CommitText(sender);
        _ = _viewModel.ResolveSalesmanCommand.ExecuteAsync(null);
        BarcodeBox.Focus();
        e.Handled = true;
    }

    private void SalesmanCodeBox_LostFocus(object sender, RoutedEventArgs e)
    {
        CommitText(sender);
        _ = _viewModel.ResolveSalesmanCommand.ExecuteAsync(null);
    }

    // ── Entry row — keyboard navigation ──────────────────────────────
    // FreeQty → Qty → Rate → Add → focus back to Barcode

    // Push the focused box's typed value into the ViewModel before acting on Enter.
    // Entry boxes use the default LostFocus trigger, so Enter (no focus change)
    // would otherwise leave EntryQty / EntryRateWithGst on their old values.
    private static void CommitText(object sender)
    {
        if (sender is TextBox tb)
            tb.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
    }

    private void EntryFreeQtyBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        CommitText(sender);
        EntryQtyBox.Focus();
        EntryQtyBox.SelectAll();
        e.Handled = true;
    }

    private void EntryQtyBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        CommitText(sender);
        EntryRateBox.Focus();
        EntryRateBox.SelectAll();
        e.Handled = true;
    }

    private void EntryRateBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        CommitText(sender);
        _viewModel.AddProductCommand.Execute(null);
        e.Handled = true;
    }

    private void EntryField_AddOnEnter(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        CommitText(sender);
        _viewModel.AddProductCommand.Execute(null);
        e.Handled = true;
    }

    // ── Dropdown ─────────────────────────────────────────────────────
    private void SearchResultsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox lb && !POS.Client.Helpers.SearchDropdownNav.IsNavigating(lb) && lb.SelectedItem is StoreProductLookup lookup)
        {
            lb.SelectedItem = null;
            _viewModel.SelectSearchResultCommand.Execute(lookup);
            BarcodeBox.Focus();
        }
    }

    // ── Customer mobile ───────────────────────────────────────────────
    private void MobileBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = !e.Text.All(char.IsDigit);
    }

    // ── Add New product (quick-create modal) ───────────────────────────
    private void AddNewProduct_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Views.Common.QuickAddProductWindow(_productService) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true && dialog.CreatedProduct != null)
        {
            MessageBox.Show(
                $"Product \"{dialog.CreatedProduct.Name}\" created. Add store stock (Purchase / Transfer) before selling it.",
                "Product Created", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        BarcodeBox.Focus();
    }

    // ── Double-click a grid row → pull it into the entry row for editing ──
    private void InvoiceGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_viewModel.SelectedInvoiceItem != null)
            _viewModel.EditSelectedQtyCommand.Execute(null);
    }

    // ── Edit Qty / Rate links ─────────────────────────────────────────
    private void EditQtyLink_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        _viewModel.EditSelectedQtyCommand.Execute(null);
    }

    private void EditRateLink_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        _viewModel.EditSelectedRateCommand.Execute(null);
    }

    // ── Batch select handler ──────────────────────────────────────────
    // Fired by ViewModel after a product is resolved; shows the batch dialog.
    // Already on UI thread — event fires from a RelayCommand / async Task.
    private async void OnBatchSelectRequested(
        string productId, string productName, string? storeId, bool isWholesale)
    {
        List<InventoryBatch> batches;
        try
        {
            // Reuses the batch list prefetched during search → dialog opens instantly.
            batches = await _viewModel.FetchBatchesAsync(productId, storeId);
        }
        catch
        {
            // Network error — fall back to FIFO silently
            _viewModel.AddProductFifo();
            BarcodeBox.Focus();
            return;
        }

        // Zero batches → FIFO (server will handle); one batch → auto-select silently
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

        // Multiple batches — show modal picker
        var dialog = new BatchSelectDialog(productName, batches, isWholesale)
        {
            Owner = Window.GetWindow(this),
        };

        bool ok = dialog.ShowDialog() == true;

        if (ok && dialog.SelectedBatch != null)
            _viewModel.AddProductWithBatch(dialog.SelectedBatch);
        else if (ok && dialog.UseFifo)
            _viewModel.AddProductFifo();
        // Esc / close (ok == false) → cancelled: add nothing.

        BarcodeBox.Focus();
        BarcodeBox.SelectAll();
    }

    // ── Sale Return ───────────────────────────────────────────────────────────
    private void OnSaleReturnRequested(string saleId)
    {
        var vm     = _serviceProvider.GetRequiredService<SaleReturnViewModel>();
        var window = new SaleReturnWindow(vm)
        {
            Owner = Window.GetWindow(this),
        };
        // saleId may be empty — window shows search panel in that case
        window.LoadSale(saleId);
        window.Show();
    }
}
