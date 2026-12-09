using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;
using POS.Client.ViewModels.Billing;
using POS.Client.Views.Common.BillDetail;
using POS.Client.Views.Sales;

namespace POS.Client.Views.Purchase;

public partial class PurchaseView : UserControl
{
    private readonly PurchaseViewModel _viewModel;
    private readonly IProductService _productService;
    private readonly IServiceProvider _serviceProvider;

    public PurchaseView(PurchaseViewModel viewModel, IProductService productService, IServiceProvider serviceProvider)
    {
        InitializeComponent();
        // ↑ / ↓ highlight and Enter pick in the search dropdown(s).
        POS.Client.Helpers.SearchDropdownNav.Attach(BarcodeBox, SearchResultsList);
        POS.Client.Helpers.SearchDropdownNav.Attach(SupplierEnglishBox, SupplierSuggestionsList);
        _viewModel = viewModel;
        _productService = productService;
        _serviceProvider = serviceProvider;
        DataContext = viewModel;

        // USB reader chars always land in the barcode box, whatever has focus.
        POS.Client.Helpers.BarcodeScanCapture.Attach(this, BarcodeBox, () => !viewModel.IsBusy);

        viewModel.FocusBarcodeRequested += () => Dispatcher.BeginInvoke(() => { BarcodeBox.Focus(); BarcodeBox.SelectAll(); });
        viewModel.ProductNotFound += msg => Dispatcher.BeginInvoke(() => POS.Client.Helpers.InlineHint.Show(BarcodeBox, msg));
        viewModel.FocusQtyRequested     += () => Dispatcher.BeginInvoke(() => { EntryQtyBox.Focus();  EntryQtyBox.SelectAll();  });
        viewModel.FocusRateRequested    += () => Dispatcher.BeginInvoke(() => { EntryRateBox.Focus(); EntryRateBox.SelectAll(); });
        // Saved bills open in the shared read-only viewer; the editor stays untouched.
        viewModel.ViewBillRequested += document => Dispatcher.BeginInvoke(() =>
            BillDetailWindow.ShowModal(document, this));

        // Payment & Save: how much of the bill is paid now (Cash / UPI) and what stays payable to the supplier.
        viewModel.ShowPaymentSplitDialog += (grandTotal, triggerPrint) =>
        {
            var cashBankService = _serviceProvider.GetService<ICashBankService>();
            var lookupCache = _serviceProvider.GetService<IBillingLookupCache>();
            // Store purchase: that store's accounts. Warehouse / company purchase: company-level accounts only.
            var scopeId = viewModel.PaymentScopeStoreId;
            var dialog = new PaymentSplitDialog(grandTotal, triggerPrint, cashBankService, scopeId,
                billType: viewModel.BillType,
                accountLoader: lookupCache == null ? null : async scope =>
                {
                    var loaded = await lookupCache.GetDepositAccountsAsync(scope);
                    return string.IsNullOrEmpty(scopeId)
                        ? loaded with { Value = loaded.Value.Where(SaleBillingProfile.IsCompanyAccount).ToList() }
                        : loaded;
                },
                isSupplierPayment: true)
            {
                Owner = Window.GetWindow(this),
            };
            return dialog.ShowDialog() == true ? dialog.Result : null;
        };

        viewModel.PrintRequested        += (data, auto) => Dispatcher.BeginInvoke(() =>
        {
            var win = new PurchaseInvoicePrintWindow(data, auto) { Owner = Application.Current.MainWindow };
            win.Show();
        });

        Loaded += async (_, _) =>
        {
            try { await viewModel.InitCommand.ExecuteAsync(null); } catch { }
            BarcodeBox.Focus();
        };
    }

    // ── Global shortcuts ──────────────────────────────────────────────
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !POS.Client.Helpers.ScreenShortcutGuard.AllowReset(this)) { e.Handled = true; return; }
        if (e.Key == Key.F2)
        {
            _ = _viewModel.SaveCommand.ExecuteAsync(null);
            e.Handled = true;
        }
        else if (e.Key == Key.F3)
        {
            _ = _viewModel.SaveAndPrintCommand.ExecuteAsync(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            _ = _viewModel.ConfirmResetBillCommand.ExecuteAsync(null);
            e.Handled = true;
        }
        else if ((e.Key == Key.D || e.SystemKey == Key.D) && e.KeyboardDevice.Modifiers == ModifierKeys.Alt)
        {
            LineDiscAmountBox.Focus();
            LineDiscAmountBox.SelectAll();
            e.Handled = true;
        }
        base.OnPreviewKeyDown(e);
    }

    // ── Party field Enter navigation ──────────────────────────────────
    // English Name → Marathi Name → Address → Mobile → GSTIN → Barcode
    private void SupplierEnglishBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter || e.Key == Key.Return)
        {
            e.Handled = true;
            if (_viewModel.IsSupplierDropdownOpen)
            {
                _viewModel.SelectFirstSupplierSuggestion();
                FocusNext(SupplierMarathiBox);
            }
            else
            {
                FocusNext(SupplierMarathiBox);
            }
        }
        else if (e.Key == Key.Escape && _viewModel.IsSupplierDropdownOpen)
        {
            _viewModel.IsSupplierDropdownOpen = false;
            e.Handled = true;
        }
    }

    private void PartyField_EnterNext(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;

        if      (sender == SupplierMarathiBox) FocusNext(SupplierAddressBox);
        else if (sender == SupplierAddressBox) FocusNext(SupplierMobileBox);
        else if (sender == SupplierMobileBox)  FocusNext(SupplierGstinBox);
        else if (sender == SupplierGstinBox)   BarcodeBox.Focus();
    }

    private static void FocusNext(TextBox box)
    {
        box.Focus();
        box.SelectAll();
    }

    // ── Add New product (quick-create modal) ───────────────────────────
    // Purchase is where stock is added, so load the new item into the entry row.
    private async void AddNewProduct_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Views.Common.QuickAddProductWindow(_productService) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true && dialog.CreatedProduct != null)
        {
            var p = dialog.CreatedProduct;
            _viewModel.ProductSearch = string.IsNullOrWhiteSpace(p.Barcode) ? p.Name : p.Barcode;
            try { await _viewModel.SearchProductCommand.ExecuteAsync(null); } catch { }
        }
        BarcodeBox.Focus();
    }

    // ── Barcode box ───────────────────────────────────────────────────
    private async void BarcodeBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter || e.Key == Key.Return)
        {
            await _viewModel.SearchProductCommand.ExecuteAsync(null);
            e.Handled = true;
        }
    }

    // ── Entry row keyboard navigation ─────────────────────────────────
    // Qty → MRP → Rate → Rate+GST → Dis% → DisRs → GST% → Retail → Wholesale → Margin → Add

    private void EntryQtyBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        EntryMrpBox.Focus();
        EntryMrpBox.SelectAll();
        e.Handled = true;
    }

    private void EntryMrpBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        EntryRateBox.Focus();
        EntryRateBox.SelectAll();
        e.Handled = true;
    }

    private void EntryRateBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        EntryRateWithGstBox.Focus();
        EntryRateWithGstBox.SelectAll();
        e.Handled = true;
    }

    private void EntryRateWithGstBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        EntryDiscPercentBox.Focus();
        EntryDiscPercentBox.SelectAll();
        e.Handled = true;
    }

    private void EntryDiscPercentBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        EntryDiscAmountBox.Focus();
        EntryDiscAmountBox.SelectAll();
        e.Handled = true;
    }

    private void EntryDiscAmountBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        EntryGstPercentBox.Focus();
        EntryGstPercentBox.SelectAll();
        e.Handled = true;
    }

    private void EntryGstPercentBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        EntryRetailRateBox.Focus();
        EntryRetailRateBox.SelectAll();
        e.Handled = true;
    }

    private void EntryRetailRateBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        EntryWholesaleRateBox.Focus();
        EntryWholesaleRateBox.SelectAll();
        e.Handled = true;
    }

    private void EntryWholesaleRateBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        EntryMarginBox.Focus();
        EntryMarginBox.SelectAll();
        e.Handled = true;
    }

    private void EntryMarginBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        _viewModel.AddProductCommand.Execute(null);
        e.Handled = true;
    }

    // ── Product search dropdown ───────────────────────────────────────
    private void SearchResultsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox lb && !POS.Client.Helpers.SearchDropdownNav.IsNavigating(lb) && lb.SelectedItem is Product product)
        {
            lb.SelectedItem = null;
            _viewModel.SelectSearchResultCommand.Execute(product);
        }
    }

    // ── Supplier search dropdown ──────────────────────────────────────
    private void SupplierList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox lb && !POS.Client.Helpers.SearchDropdownNav.IsNavigating(lb) && lb.SelectedItem is Supplier supplier)
        {
            lb.SelectedItem = null;
            _viewModel.SelectSupplierCommand.Execute(supplier);
            FocusNext(SupplierMarathiBox);
        }
    }

    // ── Mobile — digits only ──────────────────────────────────────────
    private void MobileBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = !e.Text.All(char.IsDigit);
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
}
