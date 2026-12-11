using System.Text.Json;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Help;
using POS.Client.ViewModels.Reports;
using Xunit;

namespace POS.Client.Tests.Reports;

/// <summary>Franchise service stub: only the statement call is real; everything else is unused by the statement VM.</summary>
internal sealed class FakeStatementFranchiseService : IFranchiseSalesService
{
    public FranchiseBranchStatement Result { get; set; } = new();
    public List<(string Store, DateTime? From, DateTime? To, string? Fy)> Calls { get; } = new();

    public Task<FranchiseBranchStatement> GetBranchStatementAsync(string storeId, DateTime? from, DateTime? to, string? financialYearId)
    {
        Calls.Add((storeId, from, to, financialYearId));
        return Task.FromResult(Result);
    }

    public FranchiseLedger Ledger { get; set; } = new();
    public FranchiseOpeningBalance OldBalance { get; set; } = new();
    public List<(DateTime From, DateTime To)> LedgerCalls { get; } = new();
    public List<FranchiseOpeningBalance> SavedBalances { get; } = new();

    public Task<FranchiseLedger> GetLedgerAsync(string storeId, DateTime from, DateTime to)
    {
        LedgerCalls.Add((from, to));
        return Task.FromResult(Ledger);
    }
    public Task<byte[]> DownloadLedgerPdfAsync(string storeId, DateTime from, DateTime to) => throw new NotSupportedException();
    public Task<PartyStatementWhatsAppResult> SendLedgerWhatsAppAsync(string storeId, DateTime from, DateTime to) => throw new NotSupportedException();
    public Task<FranchiseOpeningBalance> GetOpeningBalanceAsync(string storeId) => Task.FromResult(OldBalance);
    public Task SaveOpeningBalanceAsync(string storeId, FranchiseOpeningBalance balance)
    {
        SavedBalances.Add(balance);
        return Task.CompletedTask;
    }

    public Task<Warehouse?> GetWarehouseAsync() => throw new NotSupportedException();
    public Task<ApiResponse<FranchiseSaleCreateResult>> CreateWithPayloadAsync(CreateFranchiseSaleRequest request) => throw new NotSupportedException();
    public Task<ApiResponse<FranchiseSaleCreateResult>> UpdateWithPayloadAsync(string id, CreateFranchiseSaleRequest request) => throw new NotSupportedException();
    public Task<SaleDetail?> GetDetailAsync(string id) => throw new NotSupportedException();
    public Task<ApiResponse<FranchiseSaleCreateResult>> CancelAsync(string id) => throw new NotSupportedException();
    public Task<ApiResponse<FranchiseSaleCreateResult>> SettleAsync(string id, SettleSaleRequest request) => throw new NotSupportedException();
    public Task<string> GetNextBillNoAsync() => throw new NotSupportedException();
    public Task<List<FranchiseSaleListItem>> GetTodayListAsync(string? storeId = null) => throw new NotSupportedException();
    public Task<PagedResponse<FranchiseSaleListItem>> GetReportAsync(ReportQuery query) => throw new NotSupportedException();
    public Task<SalesReportSummary> GetSummaryAsync(ReportQuery query) => throw new NotSupportedException();
    public Task<FranchiseAccountsReport> GetAccountsAsync(ReportQuery query) => throw new NotSupportedException();
    public Task<FranchiseBranchAccountDetail> GetBranchAccountAsync(string storeId, string? financialYearId) => throw new NotSupportedException();
    public Task<ApiResponse<FranchiseSaleCreateResult>> SettleBranchAsync(string storeId, SettleSaleRequest request, string? financialYearId) => throw new NotSupportedException();
}

public class BranchStatementTests
{
    private const string Json = """
    {
      "store": { "id": "s1", "name": "Alpha" },
      "period": { "from": "2026-04-01", "to": "2026-12-09", "financialYear": "FY 2026-27" },
      "opening": 0,
      "totals": { "debit": 1250.5, "credit": 400, "bills": 2, "payments": 1 },
      "closing": 850.5,
      "fyTotals": { "bills": 2, "sales": 1250.5, "received": 400, "outstanding": 850.5 },
      "rows": [
        { "date": "2026-06-01T04:30:00.000Z", "type": "sale", "billId": "b1", "billNo": 1, "ref": "1", "particulars": "Sale bill #1",
          "debit": 1000, "credit": 0, "balance": 1000, "itemCount": 3, "totalQty": 12 },
        { "date": "2026-06-01T04:30:00.000Z", "type": "payment", "billId": "b1", "billNo": 1, "ref": "1", "particulars": "Payment received against bill #1 (paid at bill)",
          "debit": 0, "credit": 400, "balance": 600, "method": "upi", "accountName": "Shop UPI", "accountType": "upi",
          "receivedBy": "Asha", "paymentKind": "at-bill" },
        { "date": "2026-06-05T04:30:00.000Z", "type": "sale", "billId": "b2", "billNo": 2, "ref": "2", "particulars": "Sale bill #2",
          "debit": 250.5, "credit": 0, "balance": 850.5 }
      ]
    }
    """;

    private static FranchiseBranchStatement Parse() =>
        JsonSerializer.Deserialize<FranchiseBranchStatement>(Json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

    private static (BranchStatementViewModel Vm, FakeStatementFranchiseService Svc, NoopExporter Exp) Build(bool canExport = true)
    {
        var svc = new FakeStatementFranchiseService { Result = Parse() };
        var exp = new NoopExporter();
        var perms = new FakePermissions(false, canExport ? new[] { AppModules.Sales } : Array.Empty<string>());
        var vm = new BranchStatementViewModel(svc, exp, perms, new FakeAuth(new UserInfo { Username = "u" }),
            new FranchiseBranchAccount { StoreId = "s1", StoreName = "Alpha" }, "fy1");
        return (vm, svc, exp);
    }

    [Fact]
    public async Task Load_shows_rows_header_figures_and_the_period_the_server_used()
    {
        var (vm, svc, _) = Build();
        await vm.LoadAsync();

        Assert.Single(svc.Calls);
        Assert.Equal(("s1", null, null, "fy1"), (svc.Calls[0].Store, svc.Calls[0].From, svc.Calls[0].To, svc.Calls[0].Fy));
        Assert.Equal(3, vm.Rows.Count);
        Assert.True(vm.HasRows);
        Assert.False(vm.ShowEmpty);
        Assert.Equal(0m, vm.Opening);
        Assert.Equal(1250.5m, vm.TotalDebit);
        Assert.Equal(400m, vm.TotalCredit);
        Assert.Equal(850.5m, vm.Closing);
        Assert.Equal(new DateTime(2026, 4, 1), vm.DateFrom);
        Assert.Equal(new DateTime(2026, 12, 9), vm.DateTo);
        Assert.Equal("Branch Statement — Alpha", vm.WindowTitle);
    }

    [Fact]
    public async Task Running_balance_is_previous_plus_debit_minus_credit_and_ends_at_closing()
    {
        var (vm, _, _) = Build();
        await vm.LoadAsync();

        var balance = vm.Opening;
        foreach (var row in vm.Rows)
        {
            balance += row.Debit - row.Credit;
            Assert.Equal(balance, row.Balance);
        }
        Assert.Equal(vm.Closing, vm.Rows[^1].Balance);
        // header reconciles: opening + debit - credit = closing
        Assert.Equal(vm.Closing, vm.Opening + vm.TotalDebit - vm.TotalCredit);
        // and ties to the Branch Accounts grid row (FY totals)
        Assert.Equal(vm.Statement.FyTotals.Outstanding, vm.Closing);
    }

    [Fact]
    public async Task Row_display_fields_label_bills_and_payments()
    {
        var (vm, _, _) = Build();
        await vm.LoadAsync();

        Assert.Equal("Sale Bill", vm.Rows[0].TypeLabel);
        Assert.Equal("3 items, qty 12", vm.Rows[0].Detail);
        Assert.Equal("Payment Received", vm.Rows[1].TypeLabel);
        Assert.Equal("UPI", vm.Rows[1].MethodLabel);
        Assert.Equal("Shop UPI", vm.Rows[1].AccountName);
        Assert.Equal("Asha", vm.Rows[1].ReceivedBy);
        Assert.Equal(FranchisePaymentLegKinds.AtBillLabel, vm.Rows[1].Detail);
    }

    [Fact]
    public async Task Empty_period_shows_the_empty_state()
    {
        var (vm, svc, _) = Build();
        svc.Result = new FranchiseBranchStatement { Period = new FranchiseBranchStatementPeriod { From = "2026-12-01", To = "2026-12-09" }, Opening = 100m, Closing = 100m };
        await vm.LoadAsync();

        Assert.Empty(vm.Rows);
        Assert.True(vm.ShowEmpty);
        Assert.False(vm.ShowGrid);
        Assert.Equal(100m, vm.Closing);
    }

    [Fact]
    public async Task Preset_chip_loads_the_resolved_range_and_apply_sends_the_typed_dates()
    {
        var (vm, svc, _) = Build();
        var chip = vm.PresetChips.First(c => c.Preset == POS.Client.Helpers.DateRangePreset.ThisMonth);
        await vm.SelectPresetCommand.ExecuteAsync(chip);

        var expected = POS.Client.Helpers.DateRangePresets.Resolve(POS.Client.Helpers.DateRangePreset.ThisMonth, POS.Client.Helpers.IstDateTime.Today)!.Value;
        Assert.Equal(expected.From.Date, svc.Calls[0].From);
        Assert.Equal(expected.To.Date, svc.Calls[0].To);
        Assert.True(chip.IsActive);
    }

    [Fact]
    public void Range_validation_rejects_reversed_and_over_a_year()
    {
        var (vm, _, _) = Build();
        vm.IsDetailed = false; // the 366-day cap belongs to the summary statement
        vm.DateFrom = new DateTime(2026, 5, 2); vm.DateTo = new DateTime(2026, 5, 1);
        Assert.False(vm.ValidateRange(out var m1));
        Assert.Equal(BranchStatementViewModel.RangeOrderMessage, m1);

        vm.DateFrom = new DateTime(2025, 1, 1); vm.DateTo = new DateTime(2026, 5, 1);
        Assert.False(vm.ValidateRange(out var m2));
        Assert.Equal(BranchStatementViewModel.RangeTooLongMessage, m2);

        vm.DateFrom = new DateTime(2026, 4, 1); vm.DateTo = new DateTime(2027, 3, 31);
        Assert.True(vm.ValidateRange(out _));

        vm.DateFrom = null; vm.DateTo = null;
        Assert.True(vm.ValidateRange(out _));
    }

    [Fact]
    public void Detailed_ledger_allows_a_period_longer_than_a_year_up_to_five_years()
    {
        var (vm, _, _) = Build();
        vm.DateFrom = new DateTime(2026, 11, 1); vm.DateTo = new DateTime(2027, 12, 11);
        Assert.True(vm.ValidateRange(out _));

        vm.DateFrom = new DateTime(2020, 1, 1); vm.DateTo = new DateTime(2027, 1, 1);
        Assert.False(vm.ValidateRange(out var message));
        Assert.Equal(BranchStatementViewModel.LedgerRangeTooLongMessage, message);
    }

    [Fact]
    public async Task Export_columns_cover_the_statement_and_total_debit_and_credit()
    {
        var (vm, _, exp) = Build();
        await vm.LoadAsync();

        Assert.Equal(
            new[] { "Date & Time", "Type", "Ref", "Particulars", "Method", "Account", "Received By", "Note", "Debit", "Credit", "Balance" },
            vm.ExportColumns.Select(c => c.Header));
        Assert.Equal(ExportTotal.Sum, vm.ExportColumns.First(c => c.Header == "Debit").Total);
        Assert.Equal(ExportTotal.Sum, vm.ExportColumns.First(c => c.Header == "Credit").Total);
        Assert.Equal(ExportTotal.None, vm.ExportColumns.First(c => c.Header == "Balance").Total);

        var page = await vm.FetchExportPageAsync(1, 2, CancellationToken.None);
        Assert.Equal(2, page.Rows.Count);
        Assert.Equal(3, page.TotalCount);
        var page2 = await vm.FetchExportPageAsync(2, 2, CancellationToken.None);
        Assert.Single(page2.Rows);

        var payment = vm.Rows[1];
        Assert.Equal("Shop UPI", vm.ExportColumns.First(c => c.Header == "Account").Value(payment));
        Assert.Equal(400m, vm.ExportColumns.First(c => c.Header == "Credit").Value(payment));

        await vm.ExportExcelCommand.ExecuteAsync(null);
        await vm.ExportPdfCommand.ExecuteAsync(null);
        Assert.Equal(new[] { ExportFileType.Excel, ExportFileType.Pdf }, exp.Calls);
    }

    [Fact]
    public async Task Export_filter_summary_carries_opening_totals_and_closing()
    {
        var (vm, _, _) = Build();
        await vm.LoadAsync();
        var summary = vm.ExportFilterSummary().ToDictionary(x => x.Item1, x => x.Item2);
        Assert.Equal("Alpha", summary["Branch"]);
        Assert.Contains("850.50", summary["Closing Outstanding"]);
        Assert.Contains("1,250.50", summary["Total Sales (Debit)"]);
        Assert.True(vm.CanExport);
    }

    [Fact]
    public void Export_is_hidden_without_permission()
    {
        var (vm, _, _) = Build(canExport: false);
        Assert.False(vm.CanExport);
    }
}
