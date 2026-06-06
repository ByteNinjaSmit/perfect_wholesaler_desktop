using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

public partial class SalesViewModel : BaseViewModel
{
    private readonly IProductService _productService;
    private readonly ICustomerService _customerService;
    private readonly ISalesService _salesService;

    // Customer fields
    [ObservableProperty] private string _customerEnglishName = string.Empty;
    [ObservableProperty] private string _customerMarathiName = string.Empty;
    [ObservableProperty] private string _customerAddress = string.Empty;
    [ObservableProperty] private string _customerMobile = string.Empty;
    [ObservableProperty] private string _customerAadhar = string.Empty;
    [ObservableProperty] private string _customerGstin = string.Empty;

    // Invoice fields
    [ObservableProperty] private DateTime _billDate = DateTime.Now;
    [ObservableProperty] private string _billType = "Cash";
    [ObservableProperty] private DateTime? _dueDate;
    [ObservableProperty] private bool _isWholesale;
    [ObservableProperty] private bool _isCredit;
    [ObservableProperty] private string _billNo = string.Empty;

    // Product entry
    [ObservableProperty] private string _barcodeSearch = string.Empty;
    [ObservableProperty] private string _productSearch = string.Empty;
    [ObservableProperty] private decimal _entryQty = 1;
    [ObservableProperty] private decimal _entryFreeQty;
    [ObservableProperty] private decimal _entryRateWithGst;
    [ObservableProperty] private decimal _entryDiscountPercent;
    [ObservableProperty] private decimal _entryDiscountAmount;
    [ObservableProperty] private decimal _entryGstPercent;
    [ObservableProperty] private bool _isFullSearch;
    [ObservableProperty] private string _selectedProductDisplay = string.Empty;

    // Footer
    [ObservableProperty] private string _refBillPerson = string.Empty;
    [ObservableProperty] private string _refBillNo = string.Empty;
    [ObservableProperty] private string _narration = string.Empty;
    [ObservableProperty] private decimal _receivedAmount;
    [ObservableProperty] private decimal _returnAmount;
    [ObservableProperty] private decimal _lineDiscountPercent;
    [ObservableProperty] private decimal _lineDiscountAmount;
    [ObservableProperty] private decimal _freightCharges;

    // Totals
    [ObservableProperty] private decimal _totalQty;
    [ObservableProperty] private decimal _totalMrp;
    [ObservableProperty] private decimal _taxableAmount;
    [ObservableProperty] private decimal _cgst;
    [ObservableProperty] private decimal _sgst;
    [ObservableProperty] private decimal _cess;
    [ObservableProperty] private decimal _totalDiscount;
    [ObservableProperty] private decimal _roundOff;
    [ObservableProperty] private decimal _grandTotal;
    [ObservableProperty] private decimal _lastBillAmount;
    [ObservableProperty] private string _printerStatus = "Connected";
    [ObservableProperty] private string _internetStatus = "Online";

    // Past Bills Panel
    [ObservableProperty] private bool _isPastBillsPanelVisible;

    public class PastBillDto
    {
        public string HeaderText { get; set; } = string.Empty;
        public string SubText { get; set; } = string.Empty;
        public bool IsHighlighted { get; set; }
    }

    public ObservableCollection<PastBillDto> DummyPastBills { get; } = new();

    private Product? _selectedProduct;
    private int? _selectedCustomerId;

    public ObservableCollection<SaleInvoiceItem> InvoiceItems { get; } = new();
    public ObservableCollection<Product> ProductSuggestions { get; } = new();
    public ObservableCollection<Customer> CustomerSuggestions { get; } = new();
    public List<string> BillTypes { get; } = new() { "Cash", "Credit" };

    [RelayCommand]
    public void ToggleBillType()
    {
        BillType = BillType == "Cash" ? "Credit" : "Cash";
    }

    [RelayCommand]
    public void TogglePastBillsPanel()
    {
        IsPastBillsPanelVisible = !IsPastBillsPanelVisible;
    }

    public SalesViewModel(IProductService productService, ICustomerService customerService, ISalesService salesService)
    {
        _productService = productService;
        _customerService = customerService;
        _salesService = salesService;

        // Dummy data for design
        DummyPastBills.Add(new PastBillDto { HeaderText = "(SALE)Bill No: 3 DT:. 14/04/26 02:27 P", SubText = "Rs.280", IsHighlighted = false });
        DummyPastBills.Add(new PastBillDto { HeaderText = "(SALE)Bill No: 2 DT:. 14/04/26 02:27 P", SubText = "Rs.280", IsHighlighted = true });
        DummyPastBills.Add(new PastBillDto { HeaderText = "([E] SALE)Bill No: 1 ani DT:. 14/04/26", SubText = "02:27 P Rs.2000", IsHighlighted = false });
    }

    [RelayCommand]
    public async Task InitAsync()
    {
        try
        {
            BillNo = await _salesService.GetNextBillNoAsync();
        }
        catch { BillNo = string.Empty; }
        if (string.IsNullOrEmpty(BillNo))
            BillNo = $"SALE-{DateTime.Now:yyyyMMdd}-001";
        BillDate = DateTime.Now;
        ResetEntryFields();
    }

    partial void OnBarcodeSearchChanged(string value)
    {
        if (!string.IsNullOrWhiteSpace(value) && value.Length >= 3)
            _ = SearchByBarcodeAsync(value);
    }

    partial void OnProductSearchChanged(string value)
    {
        if (!string.IsNullOrWhiteSpace(value) && value.Length >= 2)
            _ = SearchProductsAsync(value);
        else
            ProductSuggestions.Clear();
    }

    partial void OnCustomerMobileChanged(string value)
    {
        if (value.Length >= 10)
            _ = LookupCustomerAsync(value);
    }

    partial void OnEntryDiscountPercentChanged(decimal value)
    {
        if (_selectedProduct != null)
            EntryDiscountAmount = Math.Round(EntryRateWithGst * value / 100, 2);
    }

    partial void OnIsWholesaleChanged(bool value)
    {
        if (value && _selectedProduct != null)
            EntryRateWithGst = _selectedProduct.WholesaleRate;
    }

    partial void OnIsCreditChanged(bool value)
    {
        if (value && _selectedProduct != null)
            EntryRateWithGst = _selectedProduct.CreditRate;
    }

    partial void OnReceivedAmountChanged(decimal value)
    {
        ReturnAmount = Math.Max(0, value - GrandTotal);
    }

    private async Task SearchByBarcodeAsync(string barcode)
    {
        var product = await _productService.GetByBarcodeAsync(barcode);
        if (product != null)
        {
            SelectProduct(product);
            BarcodeSearch = string.Empty;
        }
    }

    private async Task SearchProductsAsync(string query)
    {
        var results = await _productService.SearchAsync(query);
        ProductSuggestions.Clear();
        foreach (var p in results) ProductSuggestions.Add(p);
    }

    private async Task LookupCustomerAsync(string mobile)
    {
        var customer = await _customerService.GetByMobileAsync(mobile);
        if (customer != null) PopulateCustomer(customer);
    }

    [RelayCommand]
    public void SelectProduct(Product product)
    {
        _selectedProduct = product;
        SelectedProductDisplay = product.Name;
        EntryRateWithGst = IsWholesale ? product.WholesaleRate :
                           IsCredit ? product.CreditRate : product.RetailRate;
        EntryGstPercent = product.GstPercent;
        EntryDiscountPercent = 0;
        EntryDiscountAmount = 0;
        EntryQty = 1;
        EntryFreeQty = 0;
        ProductSuggestions.Clear();
    }

    [RelayCommand]
    public void AddProduct()
    {
        if (_selectedProduct == null || EntryQty <= 0) return;

        var rateWithGst = EntryRateWithGst - EntryDiscountAmount;
        var gstFactor = 1 + (EntryGstPercent / 100);
        var taxableRate = gstFactor > 0 ? Math.Round(rateWithGst / gstFactor, 4) : rateWithGst;
        var totalTaxable = Math.Round(taxableRate * EntryQty, 2);
        var gstAmount = Math.Round(rateWithGst * EntryQty - totalTaxable, 2);

        var existing = InvoiceItems.FirstOrDefault(i => i.ProductId == _selectedProduct.Id && i.GstPercent == EntryGstPercent);
        if (existing != null)
        {
            existing.Qty += EntryQty;
            existing.TotalTaxable = Math.Round(taxableRate * existing.Qty, 2);
            existing.TotalMrp = Math.Round(existing.Mrp * existing.Qty, 2);
            existing.TotalAmount = Math.Round(existing.RateWithGst * existing.Qty, 2);
            var idx = InvoiceItems.IndexOf(existing);
            InvoiceItems.RemoveAt(idx);
            InvoiceItems.Insert(idx, existing);
        }
        else
        {
            var item = new SaleInvoiceItem
            {
                No = InvoiceItems.Count + 1,
                ProductId = _selectedProduct.Id,
                ProductName = _selectedProduct.Name,
                Unit = _selectedProduct.Unit,
                Qty = EntryQty,
                FreeQty = EntryFreeQty,
                Mrp = _selectedProduct.Mrp,
                DiscountPercent = EntryDiscountPercent,
                DiscountAmount = EntryDiscountAmount,
                TaxableRate = taxableRate,
                GstPercent = EntryGstPercent,
                RateWithGst = rateWithGst,
                TotalTaxable = totalTaxable,
                TotalMrp = Math.Round(_selectedProduct.Mrp * EntryQty, 2),
                TotalAmount = Math.Round(rateWithGst * EntryQty, 2)
            };
            InvoiceItems.Add(item);
        }

        RecalculateTotals();
        ResetEntryFields();
    }

    [RelayCommand]
    public void RemoveItem(SaleInvoiceItem item)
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
        SetBusy(true, "Saving invoice...");
        try
        {
            var invoice = BuildInvoice();
            var result = await _salesService.CreateAsync(invoice);
            if (result.Success)
            {
                LastBillAmount = GrandTotal;
                StatusMessage = $"Invoice {BillNo} saved successfully.";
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
    public async Task SaveAndPrintAsync()
    {
        await SaveAsync();
    }

    [RelayCommand]
    public async Task ResetBillAsync()
    {
        InvoiceItems.Clear();
        CustomerEnglishName = string.Empty;
        CustomerMarathiName = string.Empty;
        CustomerAddress = string.Empty;
        CustomerMobile = string.Empty;
        CustomerAadhar = string.Empty;
        CustomerGstin = string.Empty;
        RefBillPerson = string.Empty;
        RefBillNo = string.Empty;
        Narration = string.Empty;
        ReceivedAmount = 0;
        ReturnAmount = 0;
        LineDiscountPercent = 0;
        LineDiscountAmount = 0;
        FreightCharges = 0;
        IsWholesale = false;
        IsCredit = false;
        BillType = "Cash";
        DueDate = null;
        _selectedCustomerId = null;
        _selectedProduct = null;
        ResetEntryFields();
        RecalculateTotals();
        BillNo = await _salesService.GetNextBillNoAsync();
        if (string.IsNullOrEmpty(BillNo))
            BillNo = $"SALE-{DateTime.Now:yyyyMMdd}-001";
    }

    [RelayCommand]
    public void ClearCustomer()
    {
        CustomerEnglishName = string.Empty;
        CustomerMarathiName = string.Empty;
        CustomerAddress = string.Empty;
        CustomerMobile = string.Empty;
        CustomerAadhar = string.Empty;
        CustomerGstin = string.Empty;
        _selectedCustomerId = null;
    }

    [RelayCommand]
    public async Task SearchCustomerListAsync()
    {
        var results = await _customerService.SearchAsync(CustomerEnglishName);
        CustomerSuggestions.Clear();
        foreach (var c in results) CustomerSuggestions.Add(c);
    }

    [RelayCommand]
    public void SelectCustomer(Customer customer)
    {
        PopulateCustomer(customer);
        CustomerSuggestions.Clear();
    }

    private void PopulateCustomer(Customer c)
    {
        _selectedCustomerId = c.Id;
        CustomerEnglishName = c.EnglishName;
        CustomerMarathiName = c.MarathiName;
        CustomerAddress = c.Address;
        CustomerMobile = c.Mobile;
        CustomerAadhar = c.Aadhar;
        CustomerGstin = c.Gstin;
    }

    private void RecalculateTotals()
    {
        TotalQty = InvoiceItems.Sum(i => i.Qty);
        TotalMrp = InvoiceItems.Sum(i => i.TotalMrp);
        TaxableAmount = InvoiceItems.Sum(i => i.TotalTaxable);
        var gstTotal = InvoiceItems.Sum(i => i.TotalAmount - i.TotalTaxable);
        Cgst = Math.Round(gstTotal / 2, 2);
        Sgst = Math.Round(gstTotal / 2, 2);
        TotalDiscount = InvoiceItems.Sum(i => i.DiscountAmount * i.Qty) + LineDiscountAmount;
        var beforeRound = TaxableAmount + Cgst + Sgst + Cess - TotalDiscount + FreightCharges;
        RoundOff = Math.Round(Math.Round(beforeRound) - beforeRound, 2);
        GrandTotal = Math.Round(beforeRound) + RoundOff;
        ReturnAmount = Math.Max(0, ReceivedAmount - GrandTotal);
    }

    private void ResetEntryFields()
    {
        _selectedProduct = null;
        SelectedProductDisplay = "-";
        BarcodeSearch = string.Empty;
        ProductSearch = string.Empty;
        EntryQty = 1;
        EntryFreeQty = 0;
        EntryRateWithGst = 0;
        EntryDiscountPercent = 0;
        EntryDiscountAmount = 0;
        EntryGstPercent = 0;
    }

    private void RenumberItems()
    {
        for (int i = 0; i < InvoiceItems.Count; i++)
            InvoiceItems[i].No = i + 1;
    }

    private SaleInvoice BuildInvoice() => new()
    {
        BillNo = BillNo,
        BillDate = BillDate,
        BillType = BillType,
        DueDate = DueDate,
        IsWholesale = IsWholesale,
        IsCredit = IsCredit,
        CustomerId = _selectedCustomerId,
        CustomerName = CustomerEnglishName,
        CustomerMarathiName = CustomerMarathiName,
        CustomerAddress = CustomerAddress,
        CustomerMobile = CustomerMobile,
        CustomerAadhar = CustomerAadhar,
        CustomerGstin = CustomerGstin,
        RefBillPerson = RefBillPerson,
        RefBillNo = RefBillNo,
        Narration = Narration,
        TotalQty = TotalQty,
        TotalMrp = TotalMrp,
        TaxableAmount = TaxableAmount,
        Cgst = Cgst,
        Sgst = Sgst,
        Cess = Cess,
        LineDiscountPercent = LineDiscountPercent,
        LineDiscountAmount = LineDiscountAmount,
        FreightCharges = FreightCharges,
        RoundOff = RoundOff,
        GrandTotal = GrandTotal,
        ReceivedAmount = ReceivedAmount,
        ReturnAmount = ReturnAmount,
        Items = InvoiceItems.ToList()
    };
}
