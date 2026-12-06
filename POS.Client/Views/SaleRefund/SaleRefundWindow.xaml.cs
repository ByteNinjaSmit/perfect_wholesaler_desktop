using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;
using POS.Client.Views.Common;

namespace POS.Client.Views.SaleRefund;

/// <summary>
/// Sale refund for a customer who has no bill: the operator enters product, quantity, price and reason;
/// Save opens the shared Cash &amp; Bank payout window and only then records the refund (stock goes back on
/// the shelf or to dead stock per line, money leaves the chosen accounts).
/// </summary>
public partial class SaleRefundWindow : Window
{
    private const string Title_ = "Sale Refund";
    private const decimal MoneyEpsilon = 0.01m;

    private readonly ISaleRefundService _refunds;
    private readonly IStockLocationProvider _locations;
    private readonly ICashBankService _cashBank;
    private readonly ICashSessionService _cashSessions;
    private readonly string? _preStore;

    public SaleRefundWindow(
        ISaleRefundService refunds, IProductService products, IStockLocationProvider locations,
        ICashBankService cashBank, ICashSessionService cashSessions, string? preStore)
    {
        InitializeComponent();
        _refunds = refunds;
        _locations = locations;
        _cashBank = cashBank;
        _cashSessions = cashSessions;
        _preStore = preStore;

        LinesControl.ProductService = products;
        LinesControl.ShowRefundColumns = true;
        LinesControl.Lines.CollectionChanged += OnLinesChanged;
        UpdateTotals();
        Loaded += async (_, _) => await LoadLocationsAsync();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.F2) { e.Handled = true; Save_Click(this, new RoutedEventArgs()); return; }
        base.OnPreviewKeyDown(e);
    }

    private void OnLinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems != null) foreach (ProductLine l in e.NewItems) l.PropertyChanged += OnLineChanged;
        if (e.OldItems != null) foreach (ProductLine l in e.OldItems) l.PropertyChanged -= OnLineChanged;
        UpdateTotals();
    }

    private void OnLineChanged(object? sender, PropertyChangedEventArgs e) => UpdateTotals();

    private void UpdateTotals()
    {
        var lines = LinesControl.Lines;
        TotalText.Text = $"Refund total: ₹ {lines.Sum(l => l.Amount):N2}";
        QtyText.Text = $"{lines.Count} item(s), {lines.Sum(l => l.Qty):0.##} unit(s)";
    }

    private async Task LoadLocationsAsync()
    {
        try
        {
            var list = await _locations.GetForCurrentUserAsync();
            LocationCombo.ItemsSource = list;
            LocationCombo.SelectedItem = list.FirstOrDefault(l => !l.IsWarehouse && l.Id == _preStore) ?? list.FirstOrDefault();
            if (list.Count == 1) LocationCombo.IsEnabled = false;
        }
        catch (Exception ex) { DialogService.Error(ex.Message, Title_); }
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        LinesControl.CommitEdits();

        if (LocationCombo.SelectedItem is not StockLocation location)
        {
            DialogService.Warning("Choose the store or warehouse this refund belongs to.", Title_);
            return;
        }
        var lines = LinesControl.Lines.ToList();
        if (lines.Count == 0 || lines.Any(l => l.Qty <= 0))
        {
            DialogService.Warning("Add at least one product, each with a quantity above 0.", Title_);
            return;
        }
        if (lines.Any(l => l.Rate <= 0))
        {
            DialogService.Warning("Enter the refund price for every product.", Title_);
            return;
        }
        var total = decimal.Round(lines.Sum(l => l.Amount), 2);

        SaveBtn.IsEnabled = false;
        try
        {
            if (!await CashSessionAllowedAsync(location)) return;

            var request = new CreateSaleRefundRequest
            {
                ScopeStoreId = location.StoreId,
                ScopeWarehouseId = location.WarehouseId,
                CustomerName = NullIfBlank(NameBox.Text),
                CustomerMobile = NullIfBlank(MobileBox.Text),
                Notes = NullIfBlank(NotesBox.Text),
                Items = lines.Select(l => new SaleRefundLineRequest
                {
                    ProductId = l.ProductId, Qty = l.Qty, Rate = l.Rate,
                    ReasonCode = l.ReasonCode, Disposition = l.Disposition,
                }).ToList(),
            };

            SaleRefundRecord? created = null;
            var settlement = BuildPayout(request, location, total, r => created = r);
            var dialog = new SettlementWindow(settlement, "Pay Refund") { Owner = this };
            if (dialog.ShowDialog() == true && created != null)
            {
                DialogService.Info($"Refund {created.ReferenceNumber} of ₹{created.TotalAmount:N2} recorded.", Title_);
                DialogResult = true;
            }
        }
        catch (Exception ex) { DialogService.Error(ex.Message, Title_); }
        finally { SaveBtn.IsEnabled = true; }
    }

    /// <summary>The shared Cash &amp; Bank window, set up so the legs must add up to the whole refund.</summary>
    private SaleSettlementViewModel BuildPayout(
        CreateSaleRefundRequest request, StockLocation location, decimal total, Action<SaleRefundRecord> onCreated)
    {
        var detail = new SaleDetail
        {
            Id = string.Empty,
            BillNo = "Refund",
            StoreId = location.StoreId ?? string.Empty,
            Customer = new SaleCustomerNested { Name = request.CustomerName ?? string.Empty, Mobile = request.CustomerMobile ?? string.Empty },
            Summary = new SaleSummaryNested { GrandTotal = total, FinalAmount = total },
        };
        return new SaleSettlementViewModel(
            async req =>
            {
                var legs = req.Legs ?? new List<SettleLeg>();
                var paid = decimal.Round(legs.Sum(l => l.Amount), 2);
                if (Math.Abs(paid - total) > MoneyEpsilon)
                    return (false, $"Pay out the whole refund: ₹{total:N2} (entered ₹{paid:N2}).");

                request.Payments = legs.Select(l => new SaleRefundPaymentRequest
                {
                    Method = l.Method, AccountId = l.AccountId ?? string.Empty, Amount = l.Amount,
                }).ToList();
                var record = await _refunds.CreateAsync(request);
                if (record == null) return (false, "The refund could not be saved.");
                onCreated(record);
                return (true, string.Empty);
            },
            _cashBank, detail,
            accountStoreId: location.StoreId,
            accountFilter: location.IsWarehouse ? a => string.IsNullOrEmpty(a.ScopeStoreId) : null)
        {
            OutstandingCaption = "Refund to pay the customer",
            TotalCaption = "Refund total: Rs. ",
            PaidCaption = "Already refunded: Rs. ",
        };
    }

    /// <summary>A refund moves cash, so a store needs a cash session opened today (same rule as Sale Return).</summary>
    private async Task<bool> CashSessionAllowedAsync(StockLocation location)
    {
        if (location.IsWarehouse) return true;
        CashSession? active;
        try { active = await _cashSessions.GetActiveAsync(location.StoreId); }
        catch { return true; } // a network blip must not brick the screen; the server still validates the payout
        var result = CashSessionGate.Evaluate(active, location.Name, Title_);
        if (!result.Allowed) DialogService.Warning(result.Message, Title_);
        return result.Allowed;
    }

    private static string? NullIfBlank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
