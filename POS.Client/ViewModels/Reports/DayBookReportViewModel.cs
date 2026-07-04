using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Day Book — an owner-facing daily performance + cash-movement snapshot. Reuses
/// the shared report filter bar (date range + financial year + store scope) and
/// renders the result as a strip of titled section cards (Sales / Profit /
/// Cash &amp; Bank / Collections / Payments / Expenses / Statistics), each built
/// from the same reusable metric template.
///
/// Scope (enforced by the server from the token):
///   • super admin → scope selector (Company / Warehouse / All Stores / …).
///   • store-scoped user → their own store only.
///
/// No status / bill-type / payment / search filters — the Day Book is always
/// confirmed-invoice + settled-money based.
/// </summary>
public partial class DayBookReportViewModel : ReportListViewModel
{
    private readonly IDayBookReportService _dayBook;

    public ObservableCollection<DayBookSection> Sections { get; } = new();

    [ObservableProperty] private bool _hasData;
    [ObservableProperty] private decimal _netProfit;

    protected override string ModuleKey => AppModules.Sales;

    public override bool SupportsScope => true;
    public override bool ShowTypeFilters => false;
    public override bool ShowStatusFilter => false;
    public override bool ShowSearch => false;
    // Day Book is a single-day report — one "Business Date" picker, defaults to today.
    public override bool SingleDayMode => true;

    public DayBookReportViewModel(
        IDayBookReportService dayBook,
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions)
        : base(financialYearService, storeService, auth, permissions)
    {
        _dayBook = dayBook;
    }

    protected override async Task LoadAsync()
    {
        var summary = await _dayBook.GetSummaryAsync(BuildQuery());
        BuildSections(summary);

        NetProfit = summary.Profit.NetProfit;
        ResultTotal = summary.Profit.NetProfit;
        HasData = summary.Stats.TotalBills > 0
                  || summary.Sales.TotalSales != 0
                  || summary.CashBank.CashReceived != 0
                  || summary.CashBank.BankReceived != 0;

        // Summary report — no pagination.
        TotalCount = summary.Stats.TotalBills;
        TotalPages = 1;
        Page = 1;
    }

    /// <summary>Flatten the summary DTO into the reusable section/metric cards.</summary>
    private void BuildSections(DayBookSummary s)
    {
        Sections.Clear();

        Sections.Add(Section("Sales", "#0D2A4A",
            Money("Total Sales", s.Sales.TotalSales, highlight: true),
            Positive("Cash Sales", s.Sales.CashSales),
            Positive("Bank / UPI / Card Sales", s.Sales.BankSales),
            Money("Credit Sales", s.Sales.CreditSales),
            Negative("Sales Return", s.Sales.SalesReturn)));

        Sections.Add(Section("Profit", "#1B8A4B",
            Positive("Sales Profit (Gross)", s.Profit.GrossProfit),
            Negative("Expenses", s.Profit.Expenses),
            Positive("Other Income", s.Profit.OtherIncome),
            Money("Net Day Profit", s.Profit.NetProfit, highlight: true)));

        Sections.Add(Section("Cash & Bank", "#0B6E99",
            Money("Opening Cash", s.CashBank.OpeningCash),
            Positive("Cash Received", s.CashBank.CashReceived),
            Negative("Cash Paid", s.CashBank.CashPaid),
            Money("Closing Cash", s.CashBank.ClosingCash, highlight: true),
            Positive("Bank Received", s.CashBank.BankReceived),
            Negative("Bank Paid", s.CashBank.BankPaid),
            Money("Closing Bank", s.CashBank.ClosingBank)));

        Sections.Add(Section("Collections", "#6A4A9C",
            Positive("Customer Collections", s.Collections.CustomerCollections),
            Positive("Customer Advance Received", s.Collections.CustomerAdvance)));

        Sections.Add(Section("Payments", "#B45309",
            Negative("Supplier Payments", s.Payments.SupplierPayments),
            Negative("Supplier Advance Paid", s.Payments.SupplierAdvance)));

        Sections.Add(Section("Expenses", "#9A2C2C",
            Negative("Total Expenses", s.Expenses.TotalExpenses, highlight: true)));

        Sections.Add(Section("Statistics", "#334155",
            Count("Total Bills", s.Stats.TotalBills),
            Count("Total Customers", s.Stats.TotalCustomers),
            Count("Total Items Sold", s.Stats.TotalItemsSold),
            Count("Total Quantity Sold", s.Stats.TotalQtySold),
            Money("Average Bill Value", s.Stats.AverageBillValue, highlight: true)));
    }

    private static DayBookSection Section(string title, string accent, params DayBookMetric[] metrics)
    {
        var section = new DayBookSection { Title = title, Accent = accent };
        foreach (var m in metrics) section.Metrics.Add(m);
        return section;
    }

    private static DayBookMetric Money(string label, decimal value, bool highlight = false) =>
        new() { Label = label, Value = value, Kind = DayBookMetricKind.Money, IsHighlight = highlight };

    private static DayBookMetric Positive(string label, decimal value, bool highlight = false) =>
        new() { Label = label, Value = value, Kind = DayBookMetricKind.Positive, IsHighlight = highlight };

    private static DayBookMetric Negative(string label, decimal value, bool highlight = false) =>
        new() { Label = label, Value = value, Kind = DayBookMetricKind.Negative, IsHighlight = highlight };

    private static DayBookMetric Count(string label, decimal value, bool highlight = false) =>
        new() { Label = label, Value = value, Kind = DayBookMetricKind.Count, IsHighlight = highlight };
}
