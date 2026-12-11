using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Franchise Report — one row per franchise (any store that buys from the warehouse): retail Sales, Purchase (billed by
/// the warehouse), Received, Outstanding, Profit, Margin, Bills and the last bill / payment dates. Purchase, Received and
/// Outstanding are the same numbers as Franchise Sale List ▸ Branch Accounts (the server uses one builder), so the two
/// screens always agree for the same financial year / filters.
/// Row actions: View Statement (ledger window) and Receive (branch receipt dialog). The bottom pane lists every payment of
/// the selected franchise (Payments | By Account). Export and Print follow the filters on screen.
/// </summary>
public partial class FranchiseAnalyticsReportViewModel : ReportListViewModel
{
    public const string PrintTitle = "Franchise Report";
    public const string HintText = "Sales = retail · Purchase = wholesale from warehouse";
    private const string NothingOwedMessage = "This franchise has no outstanding balance.";

    private readonly IReportAnalyticsService _reports;
    private readonly IFranchiseSalesService _franchise;
    private readonly ICashBankService _cashBank;
    private readonly ITabularExportService _exporter;
    private readonly IAuthService _auth;

    /// <summary>Franchise rows + totals + selection + inline error + payments feed (shared accounts-panel state).</summary>
    public BillAccountsState<FranchiseAnalyticsRow> Accounts { get; } = new();

    /// <summary>Stat strip figures (recomputed from the rows on every load).</summary>
    [ObservableProperty] private FranchiseReportTotals _totals = new();

    protected override string ModuleKey => AppModules.Sales;
    public override bool SupportsScope => true;
    public override bool ShowDatePresets => true;
    public override bool ShowTypeFilters => false;      // only invoices carry money; the Bill Type / method filters do not apply
    public override bool ShowStatusFilter => false;
    public override bool ShowPaymentStatusFilter => true;
    public override bool ShowSearch => true;             // franchise (store) name

    /// <summary>Money-in on franchise credit belongs to head office (the seller), as on the Franchise Sale List.</summary>
    public bool CanReceivePayment => IsSuperAdmin;

    public string Hint => HintText;

    /// <summary>Raised so the view can open the branch statement window.</summary>
    public event Action<BranchStatementViewModel>? BranchStatementRequested;

    /// <summary>Raised so the view can open the "Receive from branch" dialog (refresh the grid after it settles).</summary>
    public event Action<BranchReceiveViewModel>? ReceiveBranchRequested;

    /// <summary>Raised with the print job; the view shows it in the standard print preview.</summary>
    public event Action<PrintJob>? PrintPreviewRequested;

    public FranchiseAnalyticsReportViewModel(
        IReportAnalyticsService reports,
        IFranchiseSalesService franchise,
        ICashBankService cashBank,
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions,
        ITabularExportService exporter)
        : base(financialYearService, storeService, auth, permissions, exporter)
    {
        _reports = reports;
        _franchise = franchise;
        _cashBank = cashBank;
        _exporter = exporter;
        _auth = auth;
        // Every payment of the selected franchise for the report's financial year (same call as the Receive dialog).
        Accounts.UsePayments(new GroupPaymentsState(async storeId =>
            (await _franchise.GetBranchAccountAsync(storeId, SelectedFinancialYear?.Id)).Payments));
    }

    // ── Export (Excel / PDF) and Print share the columns ────────
    private static readonly IReadOnlyList<ExportColumn> ExportCols = ExportColumnBuilder.For<FranchiseAnalyticsRow>()
        .Text("Franchise", r => r.StoreName)
        .Integer("Bills", r => r.Bills, ExportTotal.Sum)
        .Currency("Sales (retail)", r => r.RetailSales, ExportTotal.Sum)
        .Currency("Purchase (wholesale)", r => r.Sales, ExportTotal.Sum)
        .Currency("Received", r => r.Received, ExportTotal.Sum)
        .Currency("Outstanding", r => r.Outstanding, ExportTotal.Sum)
        .Currency("Profit", r => r.Profit, ExportTotal.Sum)
        .Percent("Margin %", r => r.MarginPct)
        .DateTime("Last Bill", r => r.LastBillDate)
        .DateTime("Last Payment", r => r.LastPaymentDate)
        .Build();

    public override string ExportTitle => "Franchise Report";
    public override IReadOnlyList<ExportColumn> ExportColumns => ExportCols;

    protected override async Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct)
    {
        var rows = (await _reports.GetFranchiseAsync(query)).Select(FranchiseAnalyticsRow.From).Cast<object>().ToList();
        return new ExportPage(rows, rows.Count);
    }

    protected override async Task LoadAsync()
    {
        var rows = (await _reports.GetFranchiseAsync(BuildQuery())).Select(FranchiseAnalyticsRow.From).ToList();
        Totals = FranchiseReportTotals.From(rows);
        Accounts.Apply(Totals.AsAccountTotals(), rows);
        ResultTotal = Totals.Profit;
        TotalCount = rows.Count;
        TotalPages = 1;
        Page = 1;
    }

    // ── Row actions ─────────────────────────────────────────────
    /// <summary>Open the branch statement (ledger) of a franchise: the clicked row, else the selected one.</summary>
    [RelayCommand]
    private void ViewBranchStatement(FranchiseAnalyticsRow? row)
    {
        row ??= Accounts.Selected;
        if (row == null) return;
        BranchStatementRequested?.Invoke(new BranchStatementViewModel(
            _franchise, _exporter, Permissions, _auth, row, SelectedFinancialYear?.Id));
    }

    /// <summary>Receive ONE payment from the franchise; the server applies it to the oldest due bills first.</summary>
    [RelayCommand]
    private void ReceiveBranch(FranchiseAnalyticsRow? row)
    {
        row ??= Accounts.Selected;
        if (!CanReceivePayment || row == null) return;
        if (!row.HasOutstanding)
        {
            DialogService.Info(NothingOwedMessage, "Receive Payment");
            return;
        }
        ReceiveBranchRequested?.Invoke(new BranchReceiveViewModel(_franchise, _cashBank, row, SelectedFinancialYear?.Id));
    }

    // ── Print (shared preview) ──────────────────────────────────
    [RelayCommand]
    private void Print()
    {
        if (Accounts.Groups.Count == 0) return;
        try
        {
            var doc = BuildPrintDocument();
            var user = _auth.CurrentUser;
            var business = string.IsNullOrWhiteSpace(PrintBranding.BusinessName) ? "Perfect Wholesaler" : PrintBranding.BusinessName;
            var by = string.IsNullOrWhiteSpace(user?.FullName) ? user?.Username : user.FullName;
            var job = new PrintJob
            {
                DocumentKey = POS.Client.Constants.PrintDocKeys.FranchiseReport,
                Title = PrintTitle,
                FileStem = doc.FileSlug,
                Paper = PrintPaper.A4,
                NoDialog = true,
                Paginator = new PdfTablePaginator(doc, new ExportHeader(business, PrintBranding.BusinessGstin, by ?? string.Empty, ExportFormatting.NowIst())),
            };
            if (PrintPreviewRequested != null) PrintPreviewRequested.Invoke(job);
            else PrintOutput.Print(job);
        }
        catch (Exception ex) { SetError(ex.Message); }
    }

    /// <summary>The printed report: columns above, the on-screen period / FY / scope / search / payment status in the header.</summary>
    public ExportDocument BuildPrintDocument()
    {
        var filters = ExportFilterSummary().ToList();
        filters.Add(("Total Franchise Profit", ExportFormatting.FormatInr(Totals.Profit)));
        filters.Add(("Note", HintText));
        var sheet = new ExportSheet(PrintTitle, ExportCols, Accounts.Groups.Cast<object>().ToList());
        return new ExportDocument(PrintTitle, ExportFileName.Sanitize(PrintTitle), filters, new[] { sheet });
    }
}

/// <summary>Stat-strip figures of the Franchise Report (also the footer / print totals).</summary>
public class FranchiseReportTotals
{
    public int Franchises { get; init; }
    public int Bills { get; init; }
    public decimal RetailSales { get; init; }
    public decimal Purchase { get; init; }
    public decimal Received { get; init; }
    public decimal Outstanding { get; init; }
    public decimal Profit { get; init; }
    public decimal CashReceived { get; init; }
    public decimal BankReceived { get; init; }
    public decimal UpiReceived { get; init; }

    /// <summary>Profit / retail sales (0 when nothing was sold).</summary>
    public decimal MarginPct => RetailSales > 0m ? decimal.Round(Profit / RetailSales * 100m, 2) : 0m;
    public bool IsLoss => Profit < 0m;

    public static FranchiseReportTotals From(IReadOnlyCollection<FranchiseAnalyticsRow> rows) => new()
    {
        Franchises = rows.Count,
        Bills = rows.Sum(r => r.Bills),
        RetailSales = rows.Sum(r => r.RetailSales),
        Purchase = rows.Sum(r => r.Sales),
        Received = rows.Sum(r => r.Received),
        Outstanding = rows.Sum(r => r.Outstanding),
        Profit = rows.Sum(r => r.Profit),
        CashReceived = rows.Sum(r => r.CashReceived),
        BankReceived = rows.Sum(r => r.BankReceived),
        UpiReceived = rows.Sum(r => r.UpiReceived),
    };

    /// <summary>The accounts-panel footer shape (Sales = purchase billed by the warehouse).</summary>
    public FranchiseAccountTotals AsAccountTotals() => new()
    {
        Bills = Bills, Sales = Purchase, Received = Received, Outstanding = Outstanding,
        CashReceived = CashReceived, BankReceived = BankReceived, UpiReceived = UpiReceived,
    };
}
