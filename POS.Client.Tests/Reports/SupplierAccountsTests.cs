using System.Text.Json;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Billing;
using POS.Client.Tests.Help;
using POS.Client.ViewModels.Reports;
using Xunit;

namespace POS.Client.Tests.Reports;

internal sealed class FakePartyStatements : IPartyStatementService
{
    public List<(string Party, DateTime From, DateTime To)> Loads { get; } = new();
    public PartyStatement Result { get; set; } = new();

    public Task<PartyStatement> GetStatementAsync(string partyId, DateTime from, DateTime to)
    {
        Loads.Add((partyId, from, to));
        return Task.FromResult(Result);
    }
    public Task<byte[]> DownloadPdfAsync(string partyId, DateTime from, DateTime to) => throw new NotSupportedException();
    public Task<(bool Success, string Message)> SettleAsync(string partyId, SettleSaleRequest request) => throw new NotSupportedException();
    public Task<PartyStatementWhatsAppResult> SendWhatsAppAsync(string partyId, DateTime from, DateTime to) => throw new NotSupportedException();
}

internal sealed class FakePartyList : IPartyService
{
    public Task<PagedResponse<Party>> GetAllAsync(int page = 1, int pageSize = 50, string? search = null, string? type = null) =>
        Task.FromResult(new PagedResponse<Party>());
    public Task<Party?> GetByIdAsync(string id) => throw new NotSupportedException();
    public Task<ApiResponse<Party>> CreateAsync(Party party) => throw new NotSupportedException();
    public Task<ApiResponse<Party>> UpdateAsync(Party party) => throw new NotSupportedException();
    public Task<ApiResponse<bool>> DeleteAsync(string id) => throw new NotSupportedException();
}

internal sealed class FakeReminders : IPaymentReminderService
{
    public Task<List<OverdueCustomer>> GetOverdueAsync(decimal? minAmount = null, int? minDays = null) => Task.FromResult(new List<OverdueCustomer>());
    public Task<SendReminderResult> SendAsync(string partyId) => throw new NotSupportedException();
    public Task<SendBulkRemindersResult> SendBulkAsync(SendBulkRemindersRequest request) => throw new NotSupportedException();
    public Task<PaymentReminderHistoryPage> GetHistoryAsync(string? partyId = null, int page = 1, int limit = 30) => throw new NotSupportedException();
}

internal sealed class FakeNav : INavigationService
{
    public void NavigateTo(string viewName) { }
    public void GoBack() { }
    public string CurrentView => string.Empty;
#pragma warning disable CS0067
    public event EventHandler<string>? NavigationChanged;
#pragma warning restore CS0067
}

public class SupplierAccountsTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private const string AccountsJson = """
    { "totals": { "suppliers": 2, "bills": 3, "purchases": 1850.5, "paid": 700, "outstanding": 1150.5, "cashPaid": 400, "bankPaid": 300, "upiPaid": 0 },
      "suppliers": [
        { "supplierId": "s1", "supplierName": "Acme", "bills": 2, "purchases": 1600, "paid": 700, "outstanding": 900, "ledgerPayable": 950,
          "lastBillDate": "2026-06-10T00:00:00.000Z", "lastPaymentDate": "2026-07-02T00:00:00.000Z",
          "byAccount": [ { "accountId": "a1", "accountName": "Cash in Hand", "accountType": "cash", "method": "cash", "amount": 400, "payments": 1 },
                         { "accountId": "a2", "accountName": "HDFC", "accountType": "bank", "method": "bank", "amount": 300, "payments": 1 } ] },
        { "supplierId": "s2", "supplierName": "Zed", "bills": 1, "purchases": 250.5, "paid": 0, "outstanding": 250.5, "ledgerPayable": 0, "byAccount": [] } ] }
    """;

    [Fact]
    public void Accounts_map_onto_the_shared_panel_row_and_reconcile_with_the_totals()
    {
        var dto = JsonSerializer.Deserialize<SupplierAccountsDto>(AccountsJson, Web)!;
        var rows = dto.Suppliers.Select(SupplierAccountRow.From).ToList();
        var totals = SupplierAccountMapper.ToTotals(dto.Totals);

        Assert.Equal("Acme", rows[0].DisplayName);
        Assert.Equal(1600m, rows[0].Sales);      // Purchases
        Assert.Equal(700m, rows[0].Received);    // Paid
        Assert.Equal(400m, rows[0].CashReceived);
        Assert.Equal(300m, rows[0].BankReceived);
        Assert.Equal(rows.Sum(r => r.Sales), totals.Sales);
        Assert.Equal(rows.Sum(r => r.Received), totals.Received);
        Assert.Equal(rows.Sum(r => r.Outstanding), totals.Outstanding);
        Assert.Equal(rows.Sum(r => r.CashReceived), totals.CashReceived);
        // grid outstanding of a fully-on-ledger supplier == ledger payable formula (purchases - paid)
        Assert.Equal(rows[1].Sales - rows[1].Received, rows[1].Outstanding);
    }

    [Fact]
    public void Pay_is_offered_while_the_ledger_or_the_bills_owe_money()
    {
        Assert.True(new SupplierAccountRow { Outstanding = 10m }.HasOutstanding);
        Assert.True(new SupplierAccountRow { Outstanding = 0m, LedgerPayable = 5m }.HasOutstanding);   // e.g. opening balance only
        Assert.False(new SupplierAccountRow().HasOutstanding);
    }

    [Fact]
    public async Task Payments_pane_lists_bills_settlements_and_advances_newest_first_with_footer_total()
    {
        const string json = """
        { "count": 3, "total": 1000,
          "payments": [
            { "date": "2026-07-05T10:00:00Z", "method": "cash", "accountName": "Cash in Hand", "accountType": "cash", "amount": 500, "kind": "advance", "billNo": "", "paidBy": "Asha", "note": "Advance paid" },
            { "date": "2026-07-02T10:00:00Z", "method": "bank", "accountName": "HDFC", "accountType": "bank", "amount": 300, "kind": "settlement", "billNo": "", "paidBy": "Asha", "note": "Supplier settlement" },
            { "date": "2026-06-01T10:00:00Z", "method": "cash", "accountName": "Cash in Hand", "accountType": "cash", "amount": 200, "kind": "at-bill", "billId": "p1", "billNo": "P-1", "paidBy": "Ravi" } ] }
        """;
        var dto = JsonSerializer.Deserialize<SupplierPaymentsDto>(json, Web)!;
        var state = new GroupPaymentsState(_ => Task.FromResult(dto.ToPayments()));
        await state.LoadAsync("s1");

        Assert.Equal(new[] { "Advance", "Settlement", "Paid at billing" }, state.Rows.Select(r => r.KindLabel));
        Assert.Equal(new[] { "—", "—", "P-1" }, state.Rows.Select(r => r.BillNo));
        Assert.Equal(new[] { "Asha", "Asha", "Ravi" }, state.Rows.Select(r => r.ReceivedBy));
        Assert.Equal(3, state.Count);
        Assert.Equal(1000m, state.Total);
        Assert.Equal("Advance — Advance paid", state.Rows[0].KindNote);
    }

    [Fact]
    public async Task Selecting_a_supplier_loads_its_payments_through_the_shared_accounts_state()
    {
        var state = new BillAccountsState<SupplierAccountRow>();
        var asked = new List<string>();
        state.UsePayments(new GroupPaymentsState(id => { asked.Add(id); return Task.FromResult<IReadOnlyList<FranchiseBranchPayment>>(new List<FranchiseBranchPayment>()); }));
        var dto = JsonSerializer.Deserialize<SupplierAccountsDto>(AccountsJson, Web)!;
        state.Apply(SupplierAccountMapper.ToTotals(dto.Totals), dto.Suppliers.Select(SupplierAccountRow.From));

        state.Selected = state.Groups[0];
        await state.Payments!.LastLoad;

        Assert.Equal(new[] { "s1" }, asked);
        Assert.Equal(GroupPaymentsState.NoPaymentsMessage, state.Payments.Message);
    }

    [Fact]
    public void Statement_rows_carry_method_account_and_user_and_print_them()
    {
        const string json = """
        { "date": "2026-07-02T10:00:00Z", "type": "payment", "refNo": "AB12", "particulars": "Payment made (Bank)", "debit": 0, "credit": 300, "balance": 600,
          "method": "Bank", "accountName": "HDFC", "paidBy": "Asha" }
        """;
        var row = JsonSerializer.Deserialize<PartyStatementRow>(json, Web)!;
        Assert.Equal("Bank", row.MethodDisplay);

        var bill = JsonSerializer.Deserialize<PartyStatementRow>("""{ "type": "invoice", "debit": 900, "paidAtBilling": 400, "paidAtBillingMethod": "Cash" }""", Web)!;
        Assert.Equal("Cash 400.00", bill.MethodDisplay);

        var legacy = JsonSerializer.Deserialize<PartyStatementRow>("""{ "type": "payment", "credit": 10 }""", Web)!;   // older server
        Assert.Equal(string.Empty, legacy.MethodDisplay);

        var headers = PartyStatementViewModel.PrintColumns.Select(c => c.Header).ToList();
        Assert.Equal(new[] { "Date", "Type", "Ref No", "Particulars", "Method", "Account", "By", "Debit", "Credit", "Balance" }, headers);
        Assert.Equal("HDFC", PartyStatementViewModel.PrintColumns.First(c => c.Header == "Account").Value(row));
        Assert.Equal("Asha", PartyStatementViewModel.PrintColumns.First(c => c.Header == "By").Value(row));
    }

    [Fact]
    public async Task View_Statement_preselects_the_supplier_and_loads_it_for_the_report_period()
    {
        var statements = new FakePartyStatements
        {
            Result = new PartyStatement { Party = new PartyStatementParty { PartyId = "s1", Name = "Acme", Type = PartyStatementConstants.KindSupplier } },
        };
        var vm = new PartyStatementViewModel(statements, new FakePartyList(), new FakeReminders(),
            new FakePermissions(true), new FakeAuth(new UserInfo { Username = "u" }), new FakeCashBankService(), new FakeNav());

        vm.PreselectSupplier("s1", "Acme", "", new DateTime(2026, 6, 1), new DateTime(2026, 6, 30));
        await vm.InitAsync();

        Assert.Equal(PartyStatementConstants.KindSupplier, vm.SelectedKind?.Value);
        Assert.Equal("s1", vm.SelectedParty?.PartyId);
        var load = Assert.Single(statements.Loads);
        Assert.Equal(("s1", new DateTime(2026, 6, 1), new DateTime(2026, 6, 30)), load);
        Assert.True(vm.HasStatement);
        Assert.Equal("Pay Supplier", vm.SettleButtonText.Trim().Substring(vm.SettleButtonText.Trim().IndexOf("Pay", StringComparison.Ordinal)));
    }
}
