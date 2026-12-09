using POS.Client.Models;
using POS.Client.ViewModels.Reports;
using Xunit;

namespace POS.Client.Tests.Reports;

public class GroupPaymentsStateTests
{
    private static FranchiseBranchPayment Pay(string bill, decimal amount, DateTime date, string kind = FranchisePaymentLegKinds.AtBill) =>
        new() { BillNo = bill, Amount = amount, Date = date, Kind = kind, Method = "cash", AccountName = "Cash in Hand" };

    private static FranchiseBranchAccount Branch(string id) => new() { StoreId = id, StoreName = "Branch " + id };

    private static readonly FranchiseAccountTotals NoTotals = new();

    [Fact]
    public async Task Selecting_a_branch_loads_its_payments_newest_first_and_total_is_the_sum()
    {
        var data = new List<FranchiseBranchPayment>
        {
            Pay("1", 100m, new DateTime(2026, 12, 1, 10, 0, 0)),
            Pay("3", 50.5m, new DateTime(2026, 12, 3, 9, 0, 0), FranchisePaymentLegKinds.Settlement),
            Pay("2", 25m, new DateTime(2026, 12, 2, 18, 30, 0)),
        };
        var state = new BillAccountsState<FranchiseBranchAccount>();
        state.UsePayments(new GroupPaymentsState(_ => Task.FromResult<IReadOnlyList<FranchiseBranchPayment>>(data)));
        state.Apply(NoTotals, new[] { Branch("a") });

        state.Selected = state.Groups[0];
        await state.Payments!.LastLoad;

        Assert.Equal(new[] { "3", "2", "1" }, state.Payments.Rows.Select(r => r.BillNo));
        Assert.Equal(3, state.Payments.Count);
        Assert.Equal(175.5m, state.Payments.Total);
        Assert.Equal(state.Payments.Rows.Sum(r => r.Amount), state.Payments.Total);
        Assert.False(state.Payments.HasMessage);
        Assert.False(state.Payments.IsLoading);
    }

    [Fact]
    public async Task Branch_without_payments_shows_the_empty_state()
    {
        var state = new GroupPaymentsState(_ => Task.FromResult<IReadOnlyList<FranchiseBranchPayment>>(new List<FranchiseBranchPayment>()));
        await state.LoadAsync("a");

        Assert.Empty(state.Rows);
        Assert.Equal(GroupPaymentsState.NoPaymentsMessage, state.Message);
        Assert.Equal(0m, state.Total);
        Assert.True(state.HasMessage);
    }

    [Fact]
    public async Task A_stale_response_never_overwrites_the_newer_selection()
    {
        var slow = new TaskCompletionSource<IReadOnlyList<FranchiseBranchPayment>>();
        var state = new GroupPaymentsState(key => key == "a"
            ? slow.Task
            : Task.FromResult<IReadOnlyList<FranchiseBranchPayment>>(new List<FranchiseBranchPayment> { Pay("B1", 10m, DateTime.Now) }));

        var first = state.LoadAsync("a");   // slow branch A
        await state.LoadAsync("b");         // user moved on to branch B
        slow.SetResult(new List<FranchiseBranchPayment> { Pay("A1", 999m, DateTime.Now) });
        await first;

        Assert.Equal(new[] { "B1" }, state.Rows.Select(r => r.BillNo));
        Assert.Equal(10m, state.Total);
        Assert.False(state.IsLoading);
    }

    [Fact]
    public async Task Results_are_cached_per_branch_until_the_cache_is_cleared()
    {
        var calls = 0;
        var state = new GroupPaymentsState(_ =>
        {
            calls++;
            return Task.FromResult<IReadOnlyList<FranchiseBranchPayment>>(new List<FranchiseBranchPayment> { Pay("1", 5m, DateTime.Now) });
        });

        await state.LoadAsync("a");
        await state.LoadAsync("b");
        await state.LoadAsync("a");
        Assert.Equal(2, calls);

        state.ClearCache();
        await state.LoadAsync("a");
        Assert.Equal(3, calls);
    }

    [Fact]
    public async Task Refresh_of_the_report_reloads_the_kept_selection_from_the_server()
    {
        var calls = 0;
        var state = new BillAccountsState<FranchiseBranchAccount>();
        state.UsePayments(new GroupPaymentsState(_ =>
        {
            calls++;
            return Task.FromResult<IReadOnlyList<FranchiseBranchPayment>>(new List<FranchiseBranchPayment> { Pay("1", 5m, DateTime.Now) });
        }));
        state.Apply(NoTotals, new[] { Branch("a") });
        state.Selected = state.Groups[0];
        await state.Payments!.LastLoad;
        Assert.Equal(1, calls);

        state.Apply(NoTotals, new[] { Branch("a") });   // Refresh: same branch comes back as a new row object
        await state.Payments.LastLoad;
        Assert.Equal(2, calls);
        Assert.Single(state.Payments.Rows);
    }

    [Fact]
    public async Task A_failed_load_reports_inline_and_is_not_cached()
    {
        var fail = true;
        var state = new GroupPaymentsState(_ => fail
            ? throw new InvalidOperationException("boom")
            : Task.FromResult<IReadOnlyList<FranchiseBranchPayment>>(new List<FranchiseBranchPayment> { Pay("1", 5m, DateTime.Now) }));

        await state.LoadAsync("a");
        Assert.StartsWith(GroupPaymentsState.LoadFailedPrefix, state.Message);
        Assert.Empty(state.Rows);

        fail = false;
        await state.LoadAsync("a");
        Assert.Single(state.Rows);
    }

    [Fact]
    public void Without_a_payments_feed_the_pane_stays_the_plain_accounts_breakdown()
    {
        var state = new BillAccountsState<FranchiseBranchAccount>();
        Assert.False(state.HasPaymentsFeed);
        Assert.False(state.ShowPaymentsList);
        Assert.True(state.ShowAccountsView);
    }

    [Fact]
    public void Payments_tab_is_default_and_by_account_tab_switches_the_view()
    {
        var state = new BillAccountsState<FranchiseBranchAccount>();
        state.UsePayments(new GroupPaymentsState(_ => Task.FromResult<IReadOnlyList<FranchiseBranchPayment>>(new List<FranchiseBranchPayment>())));
        Assert.True(state.ShowPaymentsList);

        state.ShowByAccountTabCommand.Execute(null);
        Assert.False(state.ShowPaymentsList);
        Assert.True(state.ShowAccountsView);

        state.ShowPaymentsTabCommand.Execute(null);
        Assert.True(state.ShowPaymentsList);
    }

    [Fact]
    public void Type_note_combines_kind_and_ledger_note()
    {
        Assert.Equal("Paid at billing", Pay("1", 1m, DateTime.Now).KindNote);
        var settle = Pay("1", 1m, DateTime.Now, FranchisePaymentLegKinds.Settlement);
        settle.Note = "Cheque 123";
        Assert.Equal("Settlement — Cheque 123", settle.KindNote);
    }
}
