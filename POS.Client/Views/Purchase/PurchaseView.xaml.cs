using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.Models;
using POS.Client.ViewModels;

namespace POS.Client.Views.Purchase;

public partial class PurchaseView : UserControl
{
    private readonly PurchaseViewModel _viewModel;

    public PurchaseView(PurchaseViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        viewModel.FocusBarcodeRequested += () => Dispatcher.BeginInvoke(() => { BarcodeBox.Focus(); BarcodeBox.SelectAll(); });
        viewModel.FocusQtyRequested     += () => Dispatcher.BeginInvoke(() => { EntryQtyBox.Focus();  EntryQtyBox.SelectAll();  });
        viewModel.FocusRateRequested    += () => Dispatcher.BeginInvoke(() => { EntryRateBox.Focus(); EntryRateBox.SelectAll(); });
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
            _ = _viewModel.ResetBillCommand.ExecuteAsync(null);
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
        if (sender is ListBox lb && lb.SelectedItem is Product product)
        {
            lb.SelectedItem = null;
            _viewModel.SelectSearchResultCommand.Execute(product);
        }
    }

    // ── Supplier search dropdown ──────────────────────────────────────
    private void SupplierList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox lb && lb.SelectedItem is Supplier supplier)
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
