using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Day Book — an owner-facing performance + cash-movement snapshot for a day or a
/// date range (quick presets Today … Last Year, or a custom From – To). Reuses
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

    // ── Hero KPI tiles (top strip) ─────────────────────────────────────────────
    [ObservableProperty] private decimal _totalSales;
    [ObservableProperty] private decimal _closingCash;
    [ObservableProperty] private decimal _closingBank;
    [ObservableProperty] private int _totalBills;
    [ObservableProperty] private string _salesSub = string.Empty;
    [ObservableProperty] private string _profitSub = string.Empty;
    [ObservableProperty] private string _cashSub = string.Empty;
    [ObservableProperty] private string _bankSub = string.Empty;
    [ObservableProperty] private string _billsSub = string.Empty;
    [ObservableProperty] private bool _profitIsLoss;

    // ── Period-aware captions (single day vs range) ────────────────────────────
    private const string SingleDayProfitLabel = "Net Day Profit";
    private const string RangeProfitLabel = "Net Profit";
    private const string BillsTodayLabel = "BILLS TODAY";
    private const string BillsSingleDayLabel = "BILLS";
    private const string BillsRangeLabel = "BILLS IN PERIOD";
    private const string RangeLimitedMessage = "End date limited to today.";

    /// <summary>Period the shown data was loaded for ("09-12-2026" or "01-11-2026 – 30-11-2026"); header subtitle.</summary>
    [ObservableProperty] private string _appliedPeriodText = string.Empty;
    [ObservableProperty] private string _profitLabel = SingleDayProfitLabel;
    [ObservableProperty] private string _profitTileLabel = SingleDayProfitLabel.ToUpperInvariant();
    [ObservableProperty] private string _billsLabel = BillsTodayLabel;

    /// <summary>Inline validation / info message under the filter bar (empty = hidden).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRangeMessage))]
    private string _rangeMessage = string.Empty;
    [ObservableProperty] private bool _rangeMessageIsError;
    public bool HasRangeMessage => !string.IsNullOrEmpty(RangeMessage);

    protected override string ModuleKey => AppModules.Sales;

    /// <summary>Reports ▸ Send on WhatsApp (shared dialog, see ReportListViewModel).</summary>
    public override string? WhatsAppShareReportType => ReportShareConstants.DayBook;

    public override bool SupportsScope => true;
    public override bool ShowTypeFilters => false;
    public override bool ShowStatusFilter => false;
    public override bool ShowSearch => false;
    // Day Book is a From/To range report with quick presets; it opens on today.
    public override bool ShowDatePresets => true;
    // Last 6 Months / Last Year roll back from today (not calendar months / previous calendar year).
    protected override bool UsesRollingDatePresets => true;
    protected override bool OpensOnToday => true;

    /// <summary>"09-12-2026" for one day, "01-11-2026 – 30-11-2026" for a range.</summary>
    public override string PeriodText => DateRangeRules.FormatPeriod(DateFrom, DateTo, ExportFormatting.FormatDate);

    public DayBookReportViewModel(
        IDayBookReportService dayBook,
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions,
        ITabularExportService exporter)
        : base(financialYearService, storeService, auth, permissions, exporter)
    {
        _dayBook = dayBook;
        DateFrom = IstDateTime.Today;
        DateTo = DateFrom;
    }

    protected override async Task LoadAsync()
    {
        var check = DateRangeRules.Validate(DateFrom, DateTo, IstDateTime.Today);
        if (check.WasClamped) DateTo = check.Range.To;
        RangeMessageIsError = !check.IsValid;
        RangeMessage = check.Error ?? (check.WasClamped ? RangeLimitedMessage : string.Empty);
        if (!check.IsValid)
        {
            ResetResult();
            return;
        }

        var query = BuildQuery();
        var summary = await _dayBook.GetSummaryAsync(query);
        var from = query.From ?? DateFrom;
        var to = query.To ?? DateTo;
        ApplyPeriodCaptions(from, to);
        BuildSections(summary, from.Date != to.Date);
        BuildHeroTiles(summary);

        NetProfit = summary.Profit.NetProfit;
        ResultTotal = summary.Profit.NetProfit;
        HasData = summary.Stats.TotalBills > 0
                  || summary.Sales.TotalSales != 0
                  || summary.CashBank.CashReceived != 0
                  || summary.CashBank.BankReceived != 0
                  || summary.CashBank.CashPaid != 0
                  || summary.CashBank.BankPaid != 0;

        // Summary report — no pagination.
        TotalCount = summary.Stats.TotalBills;
        TotalPages = 1;
        Page = 1;
    }

    /// <summary>Clears the cards and tiles (an invalid range must not leave the previous period's numbers on screen).</summary>
    private void ResetResult()
    {
        Sections.Clear();
        TotalSales = ClosingCash = ClosingBank = NetProfit = ResultTotal = 0;
        TotalBills = 0;
        SalesSub = ProfitSub = CashSub = BankSub = BillsSub = AppliedPeriodText = string.Empty;
        ProfitIsLoss = false;
        HasData = false;
        TotalCount = 0;
    }

    /// <summary>Titles that depend on whether the loaded period is today, another single day, or a range.</summary>
    private void ApplyPeriodCaptions(DateTime from, DateTime to)
    {
        var isRange = from.Date != to.Date;
        AppliedPeriodText = DateRangeRules.FormatPeriod(from, to, ExportFormatting.FormatDate);
        ProfitLabel = ProfitTitle(isRange);
        ProfitTileLabel = ProfitLabel.ToUpperInvariant();
        BillsLabel = isRange ? BillsRangeLabel
            : from.Date == IstDateTime.Today ? BillsTodayLabel
            : BillsSingleDayLabel;
    }

    private static string ProfitTitle(bool isRange) => isRange ? RangeProfitLabel : SingleDayProfitLabel;

    /// <summary>Flatten the summary DTO into the reusable section/metric cards.</summary>
    private static List<DayBookSection> BuildSectionList(DayBookSummary s, bool isRange)
    {
        var list = new List<DayBookSection>();

        list.Add(Section("Sales", "#0D2A4A",
            Money("Total Sales", s.Sales.TotalSales, highlight: true),
            Positive("Cash Sales", s.Sales.CashSales),
            Positive("Bank / UPI / Card Sales", s.Sales.BankSales),
            Money("Credit Sales", s.Sales.CreditSales),
            Negative("Sales Return", s.Sales.SalesReturn),
            Money("Net Sales", s.Sales.NetSales, highlight: true)));

        list.Add(Section("Profit", "#1B8A4B",
            Positive("Sales Profit (Gross)", s.Profit.GrossProfit),
            Negative("Expenses", s.Profit.Expenses),
            Negative("Staff Salary Paid", s.Profit.SalaryPaid),
            Positive("Other Income", s.Profit.OtherIncome),
            Money(ProfitTitle(isRange), s.Profit.NetProfit, highlight: true)));

        list.Add(Section("Cash & Bank", "#0B6E99",
            Money("Opening Cash", s.CashBank.OpeningCash),
            Positive("Cash Received", s.CashBank.CashReceived),
            Negative("Cash Paid", s.CashBank.CashPaid),
            Money("Closing Cash", s.CashBank.ClosingCash, highlight: true),
            Positive("Bank Received", s.CashBank.BankReceived),
            Negative("Bank Paid", s.CashBank.BankPaid),
            Money("Closing Bank", s.CashBank.ClosingBank),
            Money("Own Account Transfers (included above)", s.CashBank.Transfers)));

        list.Add(Section("Collections", "#6A4A9C",
            Positive("Customer Collections", s.Collections.CustomerCollections),
            Positive("Branch Collections", s.Collections.FranchiseCollections),
            Positive("Customer Advance Received", s.Collections.CustomerAdvance),
            Positive("Cash Advance Returned", s.CashAdvances.Returned)));

        list.Add(Section("Payments", "#B45309",
            Negative("Supplier Payments", s.Payments.SupplierPayments),
            Negative("Supplier Advance Paid", s.Payments.SupplierAdvance),
            Negative("Cash Advance Given", s.CashAdvances.Given)));

        list.Add(Section("Expenses", "#9A2C2C",
            Negative("Total Expenses", s.Expenses.TotalExpenses, highlight: true),
            Money("Opening Dues Booked (not in profit)", s.Expenses.OpeningBooked),
            Negative("Paid to Expense Accounts (cash / bank)", s.Expenses.PaidMoney),
            Money("Settled by Goods (exchange)", s.Expenses.PaidGoods),
            Positive("Vendor Refunds Received", s.Expenses.RefundsReceived)));

        list.Add(Section("Statistics", "#334155",
            Count("Total Bills", s.Stats.TotalBills),
            Count("Total Customers", s.Stats.TotalCustomers),
            Count("Total Items Sold", s.Stats.TotalItemsSold),
            Count("Total Quantity Sold", s.Stats.TotalQtySold),
            Money("Average Bill Value", s.Stats.AverageBillValue, highlight: true)));

        return list;
    }

    private void BuildSections(DayBookSummary s, bool isRange)
    {
        Sections.Clear();
        foreach (var section in BuildSectionList(s, isRange)) Sections.Add(section);
    }

    // -- Export (Excel / PDF): sections only, no row table --
    private IReadOnlyList<ExportSection> _exportSections = Array.Empty<ExportSection>();

    public override string ExportTitle => "Day Book";
    public override IReadOnlyList<ExportSection> ExportSections() => _exportSections;

    protected override async Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct)
    {
        var check = DateRangeRules.Validate(query.From ?? DateFrom, query.To ?? DateTo, IstDateTime.Today);
        if (!check.IsValid) throw new InvalidOperationException(check.Error);
        query.From = check.Range.From;
        query.To = check.Range.To;
        var summary = await _dayBook.GetSummaryAsync(query);
        _exportSections = BuildSectionList(summary, check.Range.From != check.Range.To)
            .Select(sec => new ExportSection(sec.Title, sec.Metrics.Select(m => (m.Label, FormatMetric(m))).ToList()))
            .ToList();
        return new ExportPage(Array.Empty<object>(), 0);
    }

    private const string CountFormat = "#,##0.##";

    private static string FormatMetric(DayBookMetric m) => m.IsCount
        ? m.Value.ToString(CountFormat, ExportFormatting.Indian)
        : ExportFormatting.FormatInr(m.Value);

    /// <summary>Populate the top KPI strip from the same summary payload.</summary>
    private void BuildHeroTiles(DayBookSummary s)
    {
        TotalSales  = s.Sales.TotalSales;
        NetProfit   = s.Profit.NetProfit;
        ClosingCash = s.CashBank.ClosingCash;
        ClosingBank = s.CashBank.ClosingBank;
        TotalBills  = s.Stats.TotalBills;
        ProfitIsLoss = s.Profit.NetProfit < 0;

        static string M(decimal v) => "₹ " + v.ToString("N0");

        SalesSub  = $"Cash {M(s.Sales.CashSales)}  ·  Bank {M(s.Sales.BankSales)}  ·  Credit {M(s.Sales.CreditSales)}";
        ProfitSub = $"Gross {M(s.Profit.GrossProfit)}  −  Expenses {M(s.Profit.Expenses)}  −  Salary {M(s.Profit.SalaryPaid)}  +  Other {M(s.Profit.OtherIncome)}";
        CashSub   = $"Opening {M(s.CashBank.OpeningCash)}  ·  In {M(s.CashBank.CashReceived)}  ·  Out {M(s.CashBank.CashPaid)}";
        BankSub   = $"Received {M(s.CashBank.BankReceived)}  ·  Paid {M(s.CashBank.BankPaid)}";
        BillsSub  = $"Avg {M(s.Stats.AverageBillValue)}  ·  {s.Stats.TotalItemsSold} items  ·  {s.Stats.TotalCustomers} customers";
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
