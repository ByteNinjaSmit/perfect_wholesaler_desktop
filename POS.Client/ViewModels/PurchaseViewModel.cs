using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

public partial class PurchaseViewModel : BaseViewModel
{
    private readonly IProductService _productService;
    private readonly IPurchaseService _purchaseService;

    // Supplier fields
    [ObservableProperty] private string _supplierName = string.Empty;
    [ObservableProperty] private string _supplierMarathiName = string.Empty;
    [ObservableProperty] private string _supplierMobile = string.Empty;
    [ObservableProperty] private string _supplierAddress = string.Empty;
    [ObservableProperty] private string _supplierGstin = string.Empty;
    [ObservableProperty] private string _stateType = "Within State";

    // Invoice
    [ObservableProperty] private DateTime _billDate = DateTime.Now;
    [ObservableProperty] private string _billNo = string.Empty;
    [ObservableProperty] private string _billType = "Credit";

    // Product entry
    [ObservableProperty] private string _entryProductSearch = string.Empty;
    [ObservableProperty] private string _entryBatch = string.Empty;
    [ObservableProperty] private string _entrySize = string.Empty;
    [ObservableProperty] private string _entryManufacturer = string.Empty;
    [ObservableProperty] private decimal _entryQty = 1;
    [ObservableProperty] private decimal _entryRate;
    [ObservableProperty] private decimal _entryRateWithGst;
    [ObservableProperty] private decimal _entryGstPercent;
    [ObservableProperty] private decimal _entryMarginPercent;
    [ObservableProperty] private decimal _entryMrp;
    [ObservableProperty] private decimal _entryRetailRate;
    [ObservableProperty] private decimal _entryWholesaleRate;
    [ObservableProperty] private decimal _entryCreditRate;
    [ObservableProperty] private bool _showDetails;
    [ObservableProperty] private string _selectedProductDisplay = string.Empty;

    // Footer
    [ObservableProperty] private string _refBillPerson = string.Empty;
    [ObservableProperty] private string _refBillNo = string.Empty;
    [ObservableProperty] private decimal _lineDiscountPercent;
    [ObservableProperty] private decimal _lineDiscountAmount;
    [ObservableProperty] private decimal _freightCharges;

    // Totals
    [ObservableProperty] private decimal _taxableAmount;
    [ObservableProperty] private decimal _sgst;
    [ObservableProperty] private decimal _igst;
    [ObservableProperty] private decimal _totalDiscount;
    [ObservableProperty] private decimal _roundOff;
    [ObservableProperty] private decimal _grandTotal;
    [ObservableProperty] private decimal _totalQty;
    [ObservableProperty] private string _pendingPayment = "0.00";
    [ObservableProperty] private string _printerStatus = "Connected";

    private Product? _selectedProduct;
    private int? _selectedSupplierId;

    public ObservableCollection<PurchaseInvoiceItem> InvoiceItems { get; } = new();
    public ObservableCollection<Product> ProductSuggestions { get; } = new();
    public ObservableCollection<Supplier> SupplierSuggestions { get; } = new();
    public List<string> StateTypes { get; } = new() { "Within State", "Outside State" };

    public PurchaseViewModel(IProductService productService, IPurchaseService purchaseService)
    {
        _productService = productService;
        _purchaseService = purchaseService;
    }

    [RelayCommand]
    public async Task InitAsync()
    {
        BillNo = await _purchaseService.GetNextBillNoAsync();
        if (string.IsNullOrEmpty(BillNo))
            BillNo = $"PUR-{DateTime.Now:yyyyMMdd}-001";
        BillDate = DateTime.Now;
        ResetEntryFields();
    }

    partial void OnEntryProductSearchChanged(string value)
    {
        if (!string.IsNullOrWhiteSpace(value) && value.Length >= 2)
            _ = SearchProductsAsync(value);
        else
            ProductSuggestions.Clear();
    }

    partial void OnEntryRateChanged(decimal value)
    {
        if (EntryGstPercent > 0)
            EntryRateWithGst = Math.Round(value * (1 + EntryGstPercent / 100), 2);
        else
            EntryRateWithGst = value;
        RecalculatePrices();
    }

    partial void OnEntryMarginPercentChanged(decimal value)
    {
        RecalculatePrices();
    }

    private void RecalculatePrices()
    {
        if (EntryMrp > 0 && EntryMarginPercent > 0)
        {
            EntryRetailRate = Math.Round(EntryMrp * (1 - EntryMarginPercent / 100), 2);
            EntryWholesaleRate = Math.Round(EntryRetailRate * 0.95m, 2);
            EntryCreditRate = Math.Round(EntryRetailRate * 0.97m, 2);
        }
    }

    private async Task SearchProductsAsync(string query)
    {
        var results = await _productService.SearchAsync(query);
        ProductSuggestions.Clear();
        foreach (var p in results) ProductSuggestions.Add(p);
    }

    [RelayCommand]
    public void SelectProduct(Product product)
    {
        _selectedProduct = product;
        SelectedProductDisplay = product.Name;
        EntryGstPercent = product.GstPercent;
        EntryMrp = product.Mrp;
        EntryRetailRate = product.RetailRate;
        EntryWholesaleRate = product.WholesaleRate;
        EntryCreditRate = product.CreditRate;
        EntryBatch = product.Batch;
        EntrySize = product.Size;
        EntryManufacturer = product.Manufacturer;
        EntryRate = product.TaxableRate;
        EntryQty = 1;
        ProductSuggestions.Clear();
    }

    [RelayCommand]
    public void AddProduct()
    {
        if (_selectedProduct == null || EntryQty <= 0) return;

        var taxableAmt = Math.Round(EntryRate * EntryQty, 2);
        var gstAmt = Math.Round((EntryRateWithGst - EntryRate) * EntryQty, 2);

        var item = new PurchaseInvoiceItem
        {
            No = InvoiceItems.Count + 1,
            ProductId = _selectedProduct.Id,
            ProductName = _selectedProduct.Name,
            Batch = EntryBatch,
            Size = EntrySize,
            Manufacturer = EntryManufacturer,
            Qty = EntryQty,
            Rate = EntryRate,
            GstPercent = EntryGstPercent,
            RateWithGst = EntryRateWithGst,
            MarginPercent = EntryMarginPercent,
            Mrp = EntryMrp,
            RetailRate = EntryRetailRate,
            WholesaleRate = EntryWholesaleRate,
            CreditRate = EntryCreditRate,
            TaxableAmount = taxableAmt,
            TotalAmount = Math.Round(EntryRateWithGst * EntryQty, 2)
        };

        InvoiceItems.Add(item);
        RecalculateTotals();
        ResetEntryFields();
    }

    [RelayCommand]
    public void RemoveItem(PurchaseInvoiceItem item)
    {
        InvoiceItems.Remove(item);
        RenumberItems();
        RecalculateTotals();
    }

    [RelayCommand]
    public async Task SaveAsync()
    {
        if (InvoiceItems.Count == 0)
        {
            StatusMessage = "Add at least one product.";
            return;
        }
        SetBusy(true, "Saving purchase...");
        try
        {
            var invoice = BuildInvoice();
            var result = await _purchaseService.CreateAsync(invoice);
            if (result.Success)
            {
                StatusMessage = $"Purchase {BillNo} saved.";
                await ResetBillAsync();
            }
            else
            {
                SetError(result.Message);
            }
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    [RelayCommand]
    public async Task SaveAndPrintAsync() => await SaveAsync();

    [RelayCommand]
    public async Task ResetBillAsync()
    {
        InvoiceItems.Clear();
        SupplierName = string.Empty;
        SupplierMarathiName = string.Empty;
        SupplierMobile = string.Empty;
        SupplierAddress = string.Empty;
        SupplierGstin = string.Empty;
        StateType = "Within State";
        RefBillPerson = string.Empty;
        RefBillNo = string.Empty;
        LineDiscountPercent = 0;
        LineDiscountAmount = 0;
        FreightCharges = 0;
        BillType = "Credit";
        _selectedSupplierId = null;
        _selectedProduct = null;
        ResetEntryFields();
        RecalculateTotals();
        BillNo = await _purchaseService.GetNextBillNoAsync();
        if (string.IsNullOrEmpty(BillNo))
            BillNo = $"PUR-{DateTime.Now:yyyyMMdd}-001";
    }

    [RelayCommand]
    public void ClearSupplier()
    {
        SupplierName = string.Empty;
        SupplierMarathiName = string.Empty;
        SupplierMobile = string.Empty;
        SupplierAddress = string.Empty;
        SupplierGstin = string.Empty;
        _selectedSupplierId = null;
    }

    [RelayCommand]
    public async Task SearchSupplierListAsync()
    {
        var results = await _purchaseService.SearchSuppliersAsync(SupplierName);
        SupplierSuggestions.Clear();
        foreach (var s in results) SupplierSuggestions.Add(s);
    }

    [RelayCommand]
    public void SelectSupplier(Supplier supplier)
    {
        _selectedSupplierId = supplier.Id;
        SupplierName = supplier.EnglishName;
        SupplierMarathiName = supplier.MarathiName;
        SupplierAddress = supplier.Address;
        SupplierMobile = supplier.Mobile;
        SupplierGstin = supplier.Gstin;
        StateType = supplier.StateType;
        SupplierSuggestions.Clear();
    }

    private void RecalculateTotals()
    {
        TotalQty = InvoiceItems.Sum(i => i.Qty);
        TaxableAmount = InvoiceItems.Sum(i => i.TaxableAmount);
        var gstTotal = InvoiceItems.Sum(i => i.TotalAmount - i.TaxableAmount);
        if (StateType == "Within State")
        {
            Sgst = Math.Round(gstTotal / 2, 2);
            Igst = 0;
        }
        else
        {
            Sgst = 0;
            Igst = Math.Round(gstTotal, 2);
        }
        TotalDiscount = LineDiscountAmount;
        var beforeRound = TaxableAmount + Sgst + Igst - TotalDiscount + FreightCharges;
        RoundOff = Math.Round(Math.Round(beforeRound) - beforeRound, 2);
        GrandTotal = Math.Round(beforeRound) + RoundOff;
    }

    private void ResetEntryFields()
    {
        _selectedProduct = null;
        SelectedProductDisplay = string.Empty;
        EntryProductSearch = string.Empty;
        EntryBatch = string.Empty;
        EntrySize = string.Empty;
        EntryManufacturer = string.Empty;
        EntryQty = 1;
        EntryRate = 0;
        EntryRateWithGst = 0;
        EntryGstPercent = 0;
        EntryMarginPercent = 0;
        EntryMrp = 0;
        EntryRetailRate = 0;
        EntryWholesaleRate = 0;
        EntryCreditRate = 0;
    }

    private void RenumberItems()
    {
        for (int i = 0; i < InvoiceItems.Count; i++)
            InvoiceItems[i].No = i + 1;
    }

    private PurchaseInvoice BuildInvoice() => new()
    {
        BillNo = BillNo,
        BillDate = BillDate,
        StateType = StateType,
        SupplierId = _selectedSupplierId,
        SupplierName = SupplierName,
        SupplierMarathiName = SupplierMarathiName,
        SupplierAddress = SupplierAddress,
        SupplierMobile = SupplierMobile,
        SupplierGstin = SupplierGstin,
        RefBillPerson = RefBillPerson,
        RefBillNo = RefBillNo,
        TaxableAmount = TaxableAmount,
        Sgst = Sgst,
        Igst = Igst,
        TotalDiscount = TotalDiscount,
        LineDiscountPercent = LineDiscountPercent,
        LineDiscountAmount = LineDiscountAmount,
        FreightCharges = FreightCharges,
        RoundOff = RoundOff,
        GrandTotal = GrandTotal,
        BillType = BillType,
        Items = InvoiceItems.ToList()
    };
}
