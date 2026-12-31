using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// One product of a product-wise report: its figures, by store or supplier, day by day, and the bills. Opened with
/// the same scope and dates as the list, so the figures equal the row.
/// </summary>
public sealed partial class ProductDetailViewModel : ObservableObject
{
    private const int BillLimit = 100;

    private readonly Func<Task<ProductDetail>> _fetch;
    private readonly ISalesService _sales;
    private readonly IPurchaseService _purchases;

    public ProductDetailViewModel(bool isSales, string name, string period, Func<Task<ProductDetail>> fetch,
        ISalesService sales, IPurchaseService purchases)
    {
        IsSales = isSales;
        _heading = name;
        PeriodText = period;
        _fetch = fetch;
        _sales = sales;
        _purchases = purchases;
        State = new ListLoadState(LoadAsync);
    }

    public bool IsSales { get; }
    public string PeriodText { get; }
    public string GroupTitle => IsSales ? "By store" : "By supplier";
    public string PartyHeader => IsSales ? "Customer" : "Supplier";
    public string AmountHeader => IsSales ? "Sales ₹" : "Amount ₹";

    public ListLoadState State { get; }

    [ObservableProperty] private string _heading;
    [ObservableProperty] private string _infoText = string.Empty;
    [ObservableProperty] private bool _isLoaded;
    [ObservableProperty] private IReadOnlyList<StatTile> _tiles = Array.Empty<StatTile>();
    [ObservableProperty] private IReadOnlyList<ProductDetailGroup> _groups = Array.Empty<ProductDetailGroup>();
    [ObservableProperty] private IReadOnlyList<ProductDetailDay> _days = Array.Empty<ProductDetailDay>();
    [ObservableProperty] private IReadOnlyList<ProductDetailBill> _bills = Array.Empty<ProductDetailBill>();
    [ObservableProperty] private string _billsNote = string.Empty;
    [ObservableProperty] private string _billMessage = string.Empty;

    /// <summary>Raised with a loaded bill; the window shows it in the usual viewer.</summary>
    public event Action<SaleDetail>? SaleBillRequested;
    public event Action<PurchaseInvoice>? PurchaseBillRequested;

    public Task LoadAsync() => State.RunAsync(FetchAsync, Show, () => IsLoaded = false, () => false);

    private async Task<ProductDetail> FetchAsync()
    {
        try
        {
            return await _fetch();
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            throw new InvalidOperationException($"{ex.Message}. An older server has no product details: update it.");
        }
    }

    private void Show(ProductDetail detail)
    {
        var product = detail.Product;
        if (!string.IsNullOrWhiteSpace(product.Name)) Heading = product.Name;
        InfoText = string.Join("   ·   ", new[]
        {
            string.IsNullOrWhiteSpace(product.Code) ? null : $"Code {product.Code}",
            string.IsNullOrWhiteSpace(product.Barcode) ? null : $"Barcode {product.Barcode}",
            product.Mrp is > 0 ? $"MRP {SessionMoney.Compact(product.Mrp.Value)}" : null,
        }.OfType<string>());

        Tiles = IsSales ? SalesTiles(detail.Totals) : PurchaseTiles(detail.Totals);
        Groups = (IsSales ? detail.ByStore : detail.BySupplier) ?? new List<ProductDetailGroup>();

        var best = detail.ByDay.Count == 0 ? 0 : detail.ByDay.Max(d => Math.Abs(d.Qty));
        foreach (var day in detail.ByDay) day.Bar = best > 0 ? (double)(Math.Max(day.Qty, 0) / best * 100) : 0;
        // Newest day first: that is what is looked for.
        Days = detail.ByDay.OrderByDescending(d => d.Date).ToList();

        Bills = detail.Bills;
        BillsNote = detail.Bills.Count == 0 ? "No bills for these filters."
            : detail.Bills.Count >= BillLimit ? $"The latest {BillLimit} bills are listed."
            : string.Empty;
        IsLoaded = true;
    }

    private static IReadOnlyList<StatTile> SalesTiles(ProductDetailTotals t) => new[]
    {
        new StatTile("Qty sold", Figure.Quantity(t.QtySold))
            { Note = t.ReturnedQty > 0 ? $"{Figure.Quantity(t.ReturnedQty)} returned" : string.Empty },
        new StatTile("Sales", SessionMoney.Compact(t.Revenue))
            { Note = $"average {SessionMoney.Compact(t.AvgSellingPrice)} each" },
        new StatTile("Cost", SessionMoney.Compact(t.Cost)),
        new StatTile("Profit", SessionMoney.Compact(t.Profit))
        {
            Tone = t.Profit < 0 ? TileTone.Bad : TileTone.Good,
            Note = $"margin {Figure.Number(t.AvgMarginPct, 1)}%",
        },
        new StatTile("Bills", t.BillCount.ToString("N0")),
    };

    private static IReadOnlyList<StatTile> PurchaseTiles(ProductDetailTotals t) => new[]
    {
        new StatTile("Qty", Figure.Quantity(t.QtyPurchased)),
        new StatTile("Amount", SessionMoney.Compact(t.PurchaseAmount)),
        new StatTile("Average rate", SessionMoney.Compact(t.AvgRate)),
        new StatTile("Bills", t.BillCount.ToString("N0")),
        new StatTile("Suppliers", t.SupplierCount.ToString("N0")),
    };

    [RelayCommand]
    private async Task OpenBillAsync(ProductDetailBill? bill)
    {
        if (bill == null) return;
        BillMessage = string.Empty;
        try
        {
            if (bill.Source == ProductDetailBill.SaleSource || (bill.Source == null && IsSales))
            {
                var sale = await _sales.GetDetailAsync(bill.Id);
                if (sale == null) BillMessage = "Bill not found.";
                else SaleBillRequested?.Invoke(sale);
            }
            else if (bill.Source == ProductDetailBill.PurchaseSource || bill.Source == null)
            {
                var purchase = await _purchases.GetByIdAsync(bill.Id);
                if (purchase == null) BillMessage = "Bill not found.";
                else PurchaseBillRequested?.Invoke(purchase);
            }
            else
            {
                BillMessage = "This is an opening stock entry, not a purchase bill.";
            }
        }
        catch (Exception ex)
        {
            BillMessage = $"Could not open the bill: {ex.Message}";
        }
    }
}
