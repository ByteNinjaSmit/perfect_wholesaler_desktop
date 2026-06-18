using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;
using POS.Client.Views.Common;
using POS.Client.Views.Sales;

namespace POS.Client.Views.FranchiseSales;

public partial class FranchiseSalesView : UserControl
{
    private readonly FranchiseSalesViewModel _viewModel;
    private readonly IProductService         _productService;
    private readonly IServiceProvider        _serviceProvider;

    public FranchiseSalesView(FranchiseSalesViewModel viewModel, IProductService productService, IServiceProvider serviceProvider)
    {
        InitializeComponent();
        _viewModel       = viewModel;
        _productService  = productService;
        _serviceProvider = serviceProvider;
        DataContext      = viewModel;

        viewModel.FocusBarcodeRequested += () => Dispatcher.BeginInvoke(() => { BarcodeBox.Focus(); BarcodeBox.SelectAll(); });
        viewModel.FocusQtyRequested     += () => Dispatcher.BeginInvoke(() => { EntryQtyBox.Focus();  EntryQtyBox.SelectAll();  });
        viewModel.FocusRateRequested    += () => Dispatcher.BeginInvoke(() => { EntryRateBox.Focus(); EntryRateBox.SelectAll(); });
        viewModel.PrintRequested += data => Dispatcher.BeginInvoke(() =>
        {
            int copies = Math.Max(1, data.PrintCount);
            for (int i = 0; i < copies; i++)
                new SalesInvoicePrintWindow(data, autoPrint: true).Show();
        });

        viewModel.ShowPaymentSplitDialog += (grandTotal, triggerPrint) =>
        {
            var cashBankService = _serviceProvider.GetService<ICashBankService>();
            // Franchise sale settles into the central (warehouse) account — no store scope.
            var dialog = new PaymentSplitDialog(grandTotal, triggerPrint, cashBankService, null)
            {
                Owner = Window.GetWindow(this),
            };
            return dialog.ShowDialog() == true ? dialog.Result : null;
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

    private async void BarcodeBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter || e.Key == Key.Return)
        {
            await _viewModel.SearchProductCommand.ExecuteAsync(null);
            e.Handled = true;
        }
    }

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

    private void SearchResultsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox lb && lb.SelectedItem is InventoryItem lookup)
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
        var dialog = new QuickAddProductWindow(_productService) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true && dialog.CreatedProduct != null)
        {
            MessageBox.Show(
                $"Product \"{dialog.CreatedProduct.Name}\" created. Add warehouse stock (Purchase / Transfer) before selling it.",
                "Product Created", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        BarcodeBox.Focus();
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

        var dialog = new BatchSelectDialog(productName, batches, isWholesale)
        {
            Owner = Window.GetWindow(this),
        };

        bool picked = dialog.ShowDialog() == true;
        if (picked && dialog.SelectedBatch != null)
            _viewModel.AddProductWithBatch(dialog.SelectedBatch);
        else
            _viewModel.AddProductFifo();

        BarcodeBox.Focus();
        BarcodeBox.SelectAll();
    }
}
