using System.Collections.ObjectModel;
using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>
/// Owner-facing daily snapshot returned by /reports/day-book/summary.
/// Scope-aware (warehouse / store / franchise / all-stores / company); store
/// scope is enforced server-side from the token. Purchases are excluded by design.
/// </summary>
public class DayBookSummary
{
    [JsonPropertyName("range")] public ProfitRange? Range { get; set; }
    [JsonPropertyName("scope")] public string Scope { get; set; } = string.Empty;
    [JsonPropertyName("sales")] public DayBookSales Sales { get; set; } = new();
    [JsonPropertyName("profit")] public DayBookProfit Profit { get; set; } = new();
    [JsonPropertyName("cashBank")] public DayBookCashBank CashBank { get; set; } = new();
    [JsonPropertyName("collections")] public DayBookCollections Collections { get; set; } = new();
    [JsonPropertyName("cashAdvances")] public DayBookCashAdvances CashAdvances { get; set; } = new();
    [JsonPropertyName("payments")] public DayBookPayments Payments { get; set; } = new();
    [JsonPropertyName("expenses")] public DayBookExpenses Expenses { get; set; } = new();
    [JsonPropertyName("stats")] public DayBookStats Stats { get; set; } = new();
}

/// <summary>Sales split by how each bill was paid when it was made (later receipts are collections).</summary>
public class DayBookSales
{
    [JsonPropertyName("totalSales")] public decimal TotalSales { get; set; }
    [JsonPropertyName("cashSales")] public decimal CashSales { get; set; }
    [JsonPropertyName("bankSales")] public decimal BankSales { get; set; }
    [JsonPropertyName("creditSales")] public decimal CreditSales { get; set; }
    [JsonPropertyName("salesReturn")] public decimal SalesReturn { get; set; }
    /// <summary>Total sales minus sales return.</summary>
    [JsonPropertyName("netSales")] public decimal NetSales { get; set; }
}

/// <summary>Gross → net earnings ladder for the day.</summary>
public class DayBookProfit
{
    [JsonPropertyName("grossProfit")] public decimal GrossProfit { get; set; }
    [JsonPropertyName("expenses")] public decimal Expenses { get; set; }
    [JsonPropertyName("salaryPaid")] public decimal SalaryPaid { get; set; }
    [JsonPropertyName("otherIncome")] public decimal OtherIncome { get; set; }
    [JsonPropertyName("netProfit")] public decimal NetProfit { get; set; }
}

/// <summary>Cash drawer + bank/UPI money movement.</summary>
public class DayBookCashBank
{
    [JsonPropertyName("openingCash")] public decimal OpeningCash { get; set; }
    [JsonPropertyName("cashReceived")] public decimal CashReceived { get; set; }
    [JsonPropertyName("cashPaid")] public decimal CashPaid { get; set; }
    [JsonPropertyName("closingCash")] public decimal ClosingCash { get; set; }
    [JsonPropertyName("openingBank")] public decimal OpeningBank { get; set; }
    [JsonPropertyName("bankReceived")] public decimal BankReceived { get; set; }
    [JsonPropertyName("bankPaid")] public decimal BankPaid { get; set; }
    [JsonPropertyName("closingBank")] public decimal ClosingBank { get; set; }
    /// <summary>Moved between own accounts; already inside the received and paid figures.</summary>
    [JsonPropertyName("transfers")] public decimal Transfers { get; set; }
}

/// <summary>Customer inflows (credit recovery + advance).</summary>
public class DayBookCollections
{
    [JsonPropertyName("customerCollections")] public decimal CustomerCollections { get; set; }
    /// <summary>Dues received from franchise branches.</summary>
    [JsonPropertyName("franchiseCollections")] public decimal FranchiseCollections { get; set; }
    [JsonPropertyName("customerAdvance")] public decimal CustomerAdvance { get; set; }
}

/// <summary>Cash advances lent to staff / customers and money returned against them.</summary>
public class DayBookCashAdvances
{
    [JsonPropertyName("given")] public decimal Given { get; set; }
    [JsonPropertyName("returned")] public decimal Returned { get; set; }
}

/// <summary>Supplier outflows (dues + advance).</summary>
public class DayBookPayments
{
    [JsonPropertyName("supplierPayments")] public decimal SupplierPayments { get; set; }
    [JsonPropertyName("supplierAdvance")] public decimal SupplierAdvance { get; set; }
}

public class DayBookExpenses
{
    [JsonPropertyName("totalExpenses")] public decimal TotalExpenses { get; set; }
    /// <summary>Opening-balance dues booked in the range (old liabilities, never part of profit).</summary>
    [JsonPropertyName("openingBooked")] public decimal OpeningBooked { get; set; }
    [JsonPropertyName("paidMoney")] public decimal PaidMoney { get; set; }
    [JsonPropertyName("paidGoods")] public decimal PaidGoods { get; set; }
    [JsonPropertyName("refundsReceived")] public decimal RefundsReceived { get; set; }
}

/// <summary>Operational vitals.</summary>
public class DayBookStats
{
    [JsonPropertyName("totalBills")] public int TotalBills { get; set; }
    [JsonPropertyName("totalCustomers")] public int TotalCustomers { get; set; }
    [JsonPropertyName("totalItemsSold")] public int TotalItemsSold { get; set; }
    [JsonPropertyName("totalQtySold")] public decimal TotalQtySold { get; set; }
    [JsonPropertyName("averageBillValue")] public decimal AverageBillValue { get; set; }
}

// ── Flattened display models (built in the view model, one reusable template) ────

/// <summary>How a metric value should render.</summary>
public enum DayBookMetricKind
{
    /// <summary>Currency, neutral (dark) foreground.</summary>
    Money,
    /// <summary>Currency, positive (green) foreground — receipts / income / totals.</summary>
    Positive,
    /// <summary>Currency, outflow (red) foreground — paid / expenses.</summary>
    Negative,
    /// <summary>Plain integer / decimal count (statistics).</summary>
    Count,
}

/// <summary>One label → value row inside a Day Book section card.</summary>
public class DayBookMetric
{
    public string Label { get; set; } = string.Empty;
    public decimal Value { get; set; }
    public DayBookMetricKind Kind { get; set; } = DayBookMetricKind.Money;
    /// <summary>Highlighted (bold, boxed) — used for the section's headline figure.</summary>
    public bool IsHighlight { get; set; }

    public bool IsCount => Kind == DayBookMetricKind.Count;
    public bool IsPositive => Kind == DayBookMetricKind.Positive;
    public bool IsNegative => Kind == DayBookMetricKind.Negative;
}

/// <summary>A titled group of metrics (Sales / Profit / Cash &amp; Bank …).</summary>
public class DayBookSection
{
    public string Title { get; set; } = string.Empty;
    public string Accent { get; set; } = "#0D2A4A";
    public ObservableCollection<DayBookMetric> Metrics { get; } = new();
}
