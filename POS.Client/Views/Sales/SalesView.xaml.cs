using System.Linq;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.Models;
using POS.Client.ViewModels;

namespace POS.Client.Views.Sales;

public partial class SalesView : UserControl
{
    private readonly SalesViewModel _viewModel;

    public SalesView(SalesViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        viewModel.FocusBarcodeRequested += () => Dispatcher.BeginInvoke(() => { BarcodeBox.Focus(); BarcodeBox.SelectAll(); });
        viewModel.FocusQtyRequested     += () => Dispatcher.BeginInvoke(() => { EntryQtyBox.Focus();  EntryQtyBox.SelectAll();  });
        viewModel.FocusRateRequested    += () => Dispatcher.BeginInvoke(() => { EntryRateBox.Focus(); EntryRateBox.SelectAll(); });
        viewModel.PrintRequested        += data => Dispatcher.BeginInvoke(() => new SalesInvoicePrintWindow(data).Show());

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
        if (e.Key == Key.Escape)
        {
            _ = _viewModel.ResetBillCommand.ExecuteAsync(null);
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

    // ── Entry row — keyboard navigation ──────────────────────────────
    // FreeQty → Qty → Rate → Add → focus back to Barcode

    private void EntryFreeQtyBox_KeyDown(object sender, KeyEventArgs e)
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
        if (e.Key != Key.Enter) return;
        _viewModel.AddProductCommand.Execute(null);
        e.Handled = true;
    }

    private void EntryField_AddOnEnter(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        _viewModel.AddProductCommand.Execute(null);
        e.Handled = true;
    }

    // ── Dropdown ─────────────────────────────────────────────────────
    private void SearchResultsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox lb && lb.SelectedItem is StoreProductLookup lookup)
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
