using POS.Client.Helpers;
using Xunit;
using static POS.Client.Tests.Cash.CorrectionTestData;

namespace POS.Client.Tests.Cash;

public class PaymentCorrectionEditorTests
{
    private static (string? Account, decimal Amount)[] Lines(PaymentCorrectionEditor editor, int group = 0) =>
        editor.Groups[group].Lines.Select(l => (l.Account?.Id, l.Amount)).ToArray();

    [Fact]
    public void Lowering_the_only_line_adds_the_other_kind_with_the_rest()
    {
        var editor = Editor();
        var cash = editor.Groups[0].Lines[0];

        Type(cash, "400");

        Assert.Equal("400", cash.AmountText); // the typed text is never reformatted
        Assert.Equal(new (string?, decimal)[] { (Drawer, 400m), (Upi, 50m) }, Lines(editor));
        Assert.Equal(0m, editor.Credit);
    }

    [Fact]
    public void Lowering_an_online_line_adds_a_cash_line()
    {
        var editor = Editor(Detail(groups: Group("bill", Leg(Upi, 450m, "upi"))));

        Type(editor.Groups[0].Lines[0], "400");

        Assert.Equal(new (string?, decimal)[] { (Upi, 400m), (Drawer, 50m) }, Lines(editor));
    }

    [Fact]
    public void Half_typed_amounts_leave_no_trace()
    {
        var editor = Editor(Detail(groups: Group("bill", Leg(Drawer, 400m))));
        var cash = editor.Groups[0].Lines[0];

        Type(cash, "3000"); // one zero too many
        Assert.Equal(0m, editor.Credit);
        Type(cash, "400"); // corrected in the same edit: the credit and the single line are back

        Assert.Equal(new (string?, decimal)[] { (Drawer, 400m) }, Lines(editor));
        Assert.Equal(50m, editor.Credit);
    }

    [Fact]
    public void With_two_lines_the_other_one_gives_and_takes()
    {
        var editor = Editor(Detail(groups: Group("bill", Leg(Drawer, 400m), Leg(Upi, 50m, "upi"))));
        var upi = editor.Groups[0].Lines[1];

        Type(upi, "120");
        Assert.Equal(new (string?, decimal)[] { (Drawer, 330m), (Upi, 120m) }, Lines(editor));

        Type(upi, "0");
        Assert.Equal(450m, editor.Groups[0].Lines[0].Amount);
        Assert.Equal(0m, editor.Credit);
    }

    [Fact]
    public void Credit_shrinks_only_when_the_typed_amount_leaves_no_room_for_it()
    {
        var editor = Editor(Detail(groups: Group("bill", Leg(Drawer, 100m))));
        var cash = editor.Groups[0].Lines[0];

        Type(cash, "60");
        Assert.Equal((60m, 40m, 350m), (cash.Amount, editor.Groups[0].Lines[1].Amount, editor.Credit));

        editor.BeginEdit();
        Type(cash, "300");
        Assert.Equal((300m, 0m, 150m), (cash.Amount, editor.Groups[0].Lines[1].Amount, editor.Credit));
    }

    [Fact]
    public void Typing_credit_takes_from_and_gives_back_to_the_bill_lines()
    {
        var editor = Editor();

        TypeCredit(editor, "50");
        Assert.Equal((400m, 50m), (editor.Groups[0].Lines[0].Amount, editor.Credit));
        Assert.Equal("50", editor.CreditText);
        Assert.Null(editor.Problem());

        editor.BeginEdit();
        TypeCredit(editor, "0");
        Assert.Equal((450m, 0m), (editor.Groups[0].Lines[0].Amount, editor.Credit));
    }

    [Fact]
    public void Credit_on_an_unpaid_bill_creates_a_cash_line_when_it_is_lowered()
    {
        var editor = Editor(Detail(groups: Group("bill")));

        TypeCredit(editor, "300");

        Assert.Equal(new (string?, decimal)[] { (Drawer, 150m) }, Lines(editor));
        Assert.Equal(300m, editor.Credit);
    }

    [Fact]
    public void Credit_above_the_unpaid_amount_blocks_save()
    {
        var editor = Editor(Detail(groups: new[] { Group("bill", Leg(Drawer, 100m)), Group("r1", Leg(Upi, 200m, "upi")) }));

        TypeCredit(editor, "400");

        Assert.Equal(250m, editor.Credit);
        Assert.Contains("Credit cannot be", editor.Problem());
    }

    [Fact]
    public void Locked_credit_keeps_each_group_at_its_amount()
    {
        var editor = Editor(Detail(creditEditable: false));

        editor.CreditText = "50"; // ignored
        Assert.Equal(450m, editor.Groups[0].Lines[0].Amount);

        Type(editor.Groups[0].Lines[0], "400");
        Assert.Null(editor.Problem()); // 400 cash + 50 UPI
        editor.Groups[0].Lines[1].RemoveCommand.Execute(null);
        Assert.Equal(450m, editor.Groups[0].Lines[0].Amount);

        editor.BeginEdit();
        Type(editor.Groups[0].Lines[0], "500");
        Assert.Contains("must stay", editor.Problem());
    }

    [Fact]
    public void One_account_bills_never_get_a_second_line()
    {
        var editor = Editor(Detail(creditEditable: false, maxLegs: 1));
        var group = editor.Groups[0];

        Assert.False(group.CanSplit);
        Type(group.Lines[0], "400");

        Assert.Single(group.Lines);
        Assert.Contains("must stay", editor.Problem());
    }

    [Fact]
    public void A_leg_never_booked_needs_an_account_and_counts_as_zero_before()
    {
        var editor = Editor(Detail(groups: Group("bill", Leg(null, 450m))));

        Assert.Contains("choose the account", editor.Problem());
        Assert.True(editor.Groups[0].Lines[0].NeedsAccount);

        editor.Groups[0].Lines[0].Account = editor.AccountChoices.First(c => c.Id == Drawer);

        Assert.Null(editor.Problem());
        var impact = Assert.Single(editor.Impacts);
        Assert.Equal((450m, 27_150m), (impact.Change, impact.BalanceAfter));
    }

    [Theory]
    [InlineData("in", -50, 50)]
    [InlineData("out", 50, -50)]
    public void Impact_follows_the_direction_of_the_document(string direction, int cash, int upi)
    {
        var editor = Editor(Detail(direction: direction));

        Type(editor.Groups[0].Lines[0], "400");

        Assert.Equal(new[] { ("Cash in Hand", (decimal)cash), ("PhonePe", (decimal)upi) },
            editor.Impacts.Select(i => (i.Name, i.Change)));
    }

    [Fact]
    public void An_account_that_would_go_below_zero_is_marked()
    {
        var editor = Editor(Detail(total: 600m, direction: "out", groups: Group("bill", Leg(Drawer, 600m))));

        editor.Groups[0].Lines[0].Account = editor.AccountChoices.First(c => c.Id == Upi);

        var upi = editor.Impacts.First(i => i.Name == "PhonePe");
        Assert.True(upi.GoesNegative);
        Assert.Equal("-600.00", upi.ChangeText);
    }

    [Fact]
    public void Unchanged_duplicate_and_bad_amounts_block_save()
    {
        var editor = Editor(Detail(groups: Group("bill", Leg(Drawer, 400m), Leg(Upi, 50m, "upi"))));
        Assert.Equal("Nothing has been changed yet.", editor.Problem());

        editor.Groups[0].Lines[1].Account = editor.AccountChoices.First(c => c.Id == Drawer);
        Assert.Contains("two lines", editor.Problem());

        editor.Groups[0].Lines[0].AmountText = "1.234";
        Assert.Contains("valid amount", editor.Problem());
    }

    [Fact]
    public void Accounts_are_listed_cash_first_with_their_balance()
    {
        var editor = Editor();

        Assert.Equal(new[] { Drawer, Upi, Bank }, editor.AccountChoices.Select(c => c.Id));
        Assert.Equal("Cash in Hand (₹26,700.00)", editor.AccountChoices[0].Label);
        Assert.Equal("Cash", editor.AccountChoices[0].GroupName);
    }

    [Fact]
    public void Quick_buttons_split_and_remove_keep_the_paid_amount()
    {
        var editor = Editor(Detail(groups: Group("bill", Leg(Drawer, 400m), Leg(Upi, 50m, "upi"))));
        var group = editor.Groups[0];

        group.AllOnlineCommand.Execute(null);
        Assert.Equal(new (string?, decimal)[] { (Upi, 450m) }, Lines(editor));

        group.AllCashCommand.Execute(null);
        Assert.Equal(new (string?, decimal)[] { (Drawer, 450m) }, Lines(editor));

        group.SplitCommand.Execute(null);
        Assert.Equal(new (string?, decimal)[] { (Drawer, 450m), (Upi, 0m) }, Lines(editor));
        Type(group.Lines[1], "50");
        Assert.Equal(400m, group.Lines[0].Amount);

        group.Lines[0].RemoveCommand.Execute(null);
        Assert.Equal(new (string?, decimal)[] { (Upi, 450m) }, Lines(editor));
        Assert.Equal(0m, editor.Credit);
    }

    [Fact]
    public void All_cash_on_an_unpaid_bill_takes_the_open_amount()
    {
        var editor = Editor(Detail(groups: Group("bill")));

        editor.Groups[0].AllCashCommand.Execute(null);

        Assert.Equal(new (string?, decimal)[] { (Drawer, 450m) }, Lines(editor));
        Assert.Equal(0m, editor.Credit);
    }

    [Fact]
    public void A_closed_account_keeps_its_money_only_and_a_hidden_balance_is_not_shown()
    {
        var detail = Detail(groups: Group("bill", Leg(Upi, 450m, "upi")));
        detail.Accounts.First(a => a.Id == Upi).Selectable = false;
        detail.Accounts.First(a => a.Id == Drawer).BalanceHidden = true;
        var editor = Editor(detail);

        Assert.Equal("Cash in Hand (—)", editor.AccountChoices.First(c => c.Id == Drawer).Label);
        var closed = editor.Groups[0].Lines[0];
        Assert.Contains(closed.Choices, c => c.Id == Upi); // stays on the line that holds it

        closed.AmountText = "400";
        Assert.Contains("can no longer be used", editor.Problem());
        closed.AmountText = "450";

        // A new line cannot pick it, and typing there leaves the closed amount alone.
        editor.Groups[0].SplitCommand.Execute(null);
        var added = editor.Groups[0].Lines[1];
        Assert.DoesNotContain(added.Choices, c => c.Id == Upi);
        Type(added, "50");
        Assert.Equal(450m, closed.Amount);
        Assert.Contains("more than the bill total", editor.Problem());
        Type(added, "0");

        closed.RemoveCommand.Execute(null);
        var impact = editor.Impacts.First(i => i.Name == "Cash in Hand");
        Assert.Equal((null, false, "(balance after —)"), (impact.BalanceAfter, impact.GoesNegative, impact.BalanceText));

        editor.Groups[0].AllOnlineCommand.Execute(null);
        Assert.Equal(new (string?, decimal)[] { (Bank, 450m) }, Lines(editor));
    }

    [Fact]
    public void Receipts_changed_elsewhere_count_under_their_tender_or_other()
    {
        var detail = Detail(total: 1000m, groups: Group("bill", Leg(Drawer, 400m)));
        detail.Locked = new()
        {
            new() { Label = "Receipt", Amount = 100m, AccountType = "upi" },
            new() { Label = "Settled with goods", Amount = 300m },
        };
        detail.Bill.Paid = 800m;
        detail.Bill.Credit = 200m;
        var editor = Editor(detail);

        Assert.Equal("Cash ₹400.00 · UPI / Bank ₹100.00 · Other ₹300.00 · Credit ₹200.00", editor.BeforeSummary);

        Type(editor.Groups[0].Lines[0], "250");

        Assert.Equal("Cash ₹250.00 · UPI / Bank ₹250.00 · Other ₹300.00 · Credit ₹200.00", editor.AfterSummary);
        Assert.Equal((800m, 200m), (editor.Paid, editor.Credit));
    }

    [Fact]
    public void The_request_sends_every_group_and_only_lines_with_money()
    {
        var editor = Editor(Detail(groups: new[] { Group("bill", Leg(Drawer, 100m), Leg(Upi, 50m, "upi")), Group("r1", Leg(Bank, 200m, "bank")) }));

        Type(editor.Groups[0].Lines[0], "150");
        var request = editor.BuildRequest("  Wrong payment mode  ");

        Assert.Equal(("v1", "Wrong payment mode"), (request.Version, request.Reason));
        Assert.Equal(new[] { "bill", "r1" }, request.Groups.Select(g => g.Key));
        Assert.Equal(new[] { (Drawer, 150m) }, request.Groups[0].Legs.Select(l => (l.AccountId, l.Amount)));
        Assert.Equal(new[] { (Bank, 200m) }, request.Groups[1].Legs.Select(l => (l.AccountId, l.Amount)));
    }
}
