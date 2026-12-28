using System.Net;
using System.Text.Json;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Tests.Billing;
using POS.Client.Tests.Reports;
using POS.Client.ViewModels;
using Xunit;
using static POS.Client.Tests.Cash.CorrectionTestData;

namespace POS.Client.Tests.Cash;

public class PaymentCorrectionViewModelTests
{
    private static PaymentCorrectionViewModel Screen(FakeCorrectionService service, string? storeId = "s1") =>
        new(service, new FakeStoreService(), new FakeAuth(new UserInfo { Username = "u", StoreId = storeId, StoreName = "Sangamner" }));

    private static PagedResponse<CorrectionBill> Page(params string[] refs) => new()
    {
        Items = refs.Select(r => new CorrectionBill { RefNo = r }).ToList(), TotalCount = refs.Length, PageSize = 25,
    };

    private static (PaymentCorrectionEditViewModel Vm, List<string> Errors) Editing(FakeCorrectionService service)
    {
        var errors = new List<string>();
        var vm = new PaymentCorrectionEditViewModel(service, "sale", "b1")
        {
            Confirm = (_, _) => true,
            ShowInfo = (_, _) => { },
            ShowError = (message, _) => errors.Add(message),
        };
        vm.LoadCommand.Execute(null);
        return (vm, errors);
    }

    private static void MakeChange(PaymentCorrectionEditViewModel vm)
    {
        Type(vm.Editor!.Groups[0].Lines[0], "400");
        vm.Reason = "Wrong payment mode";
    }

    [Fact]
    public async Task Bills_load_for_the_first_type_the_last_seven_days_and_the_own_store()
    {
        var service = new FakeCorrectionService();
        var vm = Screen(service);

        await vm.InitCommand.ExecuteAsync(null);

        var query = Assert.Single(service.BillQueries);
        Assert.Equal(("sale", "s1"), (query.Type, query.StoreId));
        Assert.Equal(6, (DateTime.Parse(query.DateTo!) - DateTime.Parse(query.DateFrom!)).Days);
        Assert.Matches(@"^\d{4}-\d{2}-\d{2}$", query.DateFrom!);
        Assert.True(vm.Bills.IsEmpty);
    }

    [Fact]
    public async Task A_failed_load_is_an_error_not_an_empty_list()
    {
        var service = new FakeCorrectionService { OnBills = (_, _) => throw new InvalidOperationException("server down") };
        var vm = Screen(service);

        await vm.InitCommand.ExecuteAsync(null);

        Assert.True(vm.Bills.HasError);
        Assert.False(vm.Bills.IsEmpty);
        service.OnBills = (_, _) => Task.FromResult(Page("7"));
        await vm.Bills.RetryCommand.ExecuteAsync(null);
        Assert.False(vm.Bills.HasError);
        Assert.Equal("7", Assert.Single(vm.Bills.Items).RefNo);
    }

    [Fact]
    public async Task An_older_reply_arriving_late_is_ignored()
    {
        var replies = new List<TaskCompletionSource<PagedResponse<CorrectionBill>>>();
        var service = new FakeCorrectionService
        {
            OnBills = (_, _) =>
            {
                replies.Add(new TaskCompletionSource<PagedResponse<CorrectionBill>>());
                return replies[^1].Task;
            },
        };
        var vm = Screen(service);
        var first = vm.InitCommand.ExecuteAsync(null);
        vm.SelectTypeCommand.Execute(vm.Types[1]);

        replies[1].SetResult(Page("new"));
        replies[0].SetResult(Page("old"));
        await first;

        Assert.Equal("new", Assert.Single(vm.Bills.Items).RefNo);
        Assert.False(vm.Bills.IsLoading);
        Assert.Equal("sale_return", service.BillQueries[^1].Type);
    }

    [Fact]
    public async Task A_reversed_date_range_explains_itself()
    {
        var vm = Screen(new FakeCorrectionService());
        await vm.InitCommand.ExecuteAsync(null);

        vm.DateFrom = vm.DateTo!.Value.AddDays(1);

        Assert.Contains("From date", vm.Bills.ErrorMessage);
    }

    [Fact]
    public async Task Failing_types_can_be_retried()
    {
        var service = new FakeCorrectionService { OnTypes = () => throw new InvalidOperationException("no network") };
        var vm = Screen(service);

        await vm.InitCommand.ExecuteAsync(null);
        Assert.True(vm.HasTypesError);

        service.OnTypes = new FakeCorrectionService().OnTypes;
        await vm.LoadTypesCommand.ExecuteAsync(null);
        Assert.False(vm.HasTypesError);
        Assert.Single(service.BillQueries);
    }

    [Fact]
    public void Save_needs_a_change_and_a_reason()
    {
        var (vm, _) = Editing(new FakeCorrectionService());
        Assert.False(vm.CanSave);
        Assert.False(vm.HasUnsavedChanges);

        Type(vm.Editor!.Groups[0].Lines[0], "400");
        Assert.Contains("reason", vm.Problem);
        vm.Reason = "no";
        Assert.False(vm.CanSave);
        vm.UseReasonCommand.Execute("Wrong account");

        Assert.True(vm.CanSave);
        Assert.True(vm.SaveCommand.CanExecute(null));
        Assert.True(vm.HasUnsavedChanges);
    }

    [Fact]
    public async Task Saving_sends_the_change_once_and_reports_back()
    {
        var sending = new TaskCompletionSource();
        var service = new FakeCorrectionService { OnSave = _ => sending.Task };
        var (vm, _) = Editing(service);
        var saved = 0;
        vm.Saved += (_, _) => saved += vm.IsSaving ? 100 : 1; // must be raised after saving ended
        MakeChange(vm);

        var first = vm.SaveCommand.ExecuteAsync(null);
        Assert.True(vm.IsSaving);
        Assert.False(vm.SaveCommand.CanExecute(null));
        await vm.SaveCommand.ExecuteAsync(null);
        sending.SetResult();
        await first;

        Assert.Single(service.Saves);
        Assert.Equal(1, saved);
        Assert.True(vm.ListIsStale);
        Assert.False(vm.HasUnsavedChanges);
    }

    [Fact]
    public async Task Declining_the_confirmation_sends_nothing()
    {
        var service = new FakeCorrectionService();
        var (vm, _) = Editing(service);
        vm.Confirm = (_, _) => false;
        MakeChange(vm);

        await vm.SaveCommand.ExecuteAsync(null);

        Assert.Empty(service.Saves);
    }

    [Fact]
    public async Task A_conflict_reloads_the_bill()
    {
        var service = new FakeCorrectionService
        {
            OnSave = _ => throw new ApiException("Somebody else changed this bill.", HttpStatusCode.Conflict, null, null),
        };
        var (vm, errors) = Editing(service);
        MakeChange(vm);

        await vm.SaveCommand.ExecuteAsync(null);

        Assert.Equal(2, service.Loads);
        Assert.StartsWith("Somebody else changed this bill.", Assert.Single(errors));
        Assert.True(vm.ListIsStale);
        Assert.False(vm.Editor!.HasChanges);
    }

    [Fact]
    public async Task A_refusal_shows_the_server_message_and_keeps_the_edit()
    {
        var service = new FakeCorrectionService
        {
            OnSave = _ => throw new ApiException("This bill is cancelled.", HttpStatusCode.BadRequest, null, null),
        };
        var (vm, errors) = Editing(service);
        MakeChange(vm);

        await vm.SaveCommand.ExecuteAsync(null);

        Assert.Equal("This bill is cancelled.", Assert.Single(errors));
        Assert.Equal(1, service.Loads);
        Assert.True(vm.HasUnsavedChanges);
        Assert.False(vm.ListIsStale);
    }

    [Fact]
    public void The_detail_reply_of_the_api_contract_reads_completely()
    {
        const string json = """
        { "bill": { "type":"sale","typeLabel":"Sale","id":"b1","refNo":124,"billDate":"2026-12-27T20:00:00Z","partyName":"Asha",
                    "partyMobile":null,"storeId":"s1","storeName":"Sangamner","direction":"in","total":450,"paid":450,
                    "cash":440,"online":0,"other":10,"credit":0,"corrected":false },
          "groups": [ { "key":"bill","kind":"at-bill","label":"Paid with the bill","date":"2026-12-27T20:00:00Z","amount":450,
                        "receivedBy":null,"legs":[{"accountId":null,"accountName":"Cash","accountType":"cash","amount":450}] } ],
          "locked": [ { "label":"Receipt R-1","date":null,"amount":10,"accountType":null } ], "creditEditable": true, "creditNote": "",
          "maxLegsPerGroup": 5, "accounts": [ { "_id":"a1","name":"Cash in Hand","type":"cash","storeId":{"_id":"s1","name":"S"},
          "currentBalance":10,"accountNumber":"","upiId":"","bankName":"" }, { "_id":"a2","name":"HDFC","type":"bank","storeId":null,"currentBalance":0 } ],
          "notice":"", "version":"3", "history": [] }
        """;

        var detail = JsonSerializer.Deserialize<CorrectionBillDetail>(json)!;

        Assert.Equal(("124", 450m), (detail.Bill.RefNo, detail.Bill.Total));
        Assert.Null(detail.Groups[0].Legs[0].AccountId);
        Assert.Equal(("s1", ""), (detail.Accounts[0].ScopeStoreId, detail.Accounts[1].ScopeStoreId));
        Assert.Equal(("Receipt R-1", null), (Assert.Single(detail.Locked).Label, detail.Locked[0].AccountType));
        Assert.Equal("Other ₹10.00", detail.Bill.OtherDisplay);
    }

    [Theory]
    [InlineData("\"Ravi\"", "Ravi")]
    [InlineData("{\"_id\":\"665f1f77bcf86cd799439011\",\"name\":\"Ravi\"}", "Ravi")]
    [InlineData("\"665f1f77bcf86cd799439011\"", "—")]
    [InlineData("null", "—")]
    public void Changed_by_reads_a_name_or_a_populated_user(string value, string expected) =>
        Assert.Equal(expected, JsonSerializer.Deserialize<CorrectionHistoryRow>($"{{\"correctedBy\":{value}}}")!.ChangedByName);

    [Fact]
    public void A_history_row_shows_the_payment_before_and_after()
    {
        var row = new CorrectionHistoryRow
        {
            TypeLabel = "Sale", RefNo = "124", Reason = "Wrong account", PartyMobile = "9800000000",
            Before = new() { Cash = 450m, Legs = { new() { AccountName = "Cash in Hand", Amount = 450m } } },
            After = new() { Cash = 400m, Credit = 50m, Legs = { new() { AccountName = "Cash in Hand", Amount = 400m } } },
        };

        var details = POS.Client.Helpers.RecordDetailsBuilder.ForCorrection(row);

        Assert.Equal("Sale 124", details.Title);
        Assert.Equal("Cash in Hand 400.00 · Credit 50.00", row.After.Summary);
        Assert.Equal(new[] { "Change", "Before", "After" }, details.Sections.Select(s => s.Title));
    }
}
