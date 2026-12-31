using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Tests.Reports;
using POS.Client.ViewModels;
using POS.Client.ViewModels.Staffing;
using Xunit;

namespace POS.Client.Tests.Staff;

public class StaffHubViewModelTests
{
    private const string In = AttendanceBoardRow.CheckedIn;
    private const string Out = AttendanceBoardRow.CheckedOut;
    private const string Absent = AttendanceBoardRow.MarkedAbsent;

    private static readonly StaffHubFilter AllStores = new(null, string.Empty);

    private static StaffOverviewRow Row(string id, string name, string state = AttendanceBoardRow.NotMarked,
        decimal due = 0, decimal advance = 0, bool left = false, string role = "salesman", string? salaryId = null) =>
        StaffHubHarness.Row(id, name, state, due, advance, left, role, salaryId);

    private static async Task<(StaffOverviewTabViewModel Tab, StaffHubHarness Harness)> Loaded(
        StaffHubHarness? harness = null, params StaffOverviewRow[] rows)
    {
        harness ??= new StaffHubHarness();
        harness.Load(rows.Length > 0 ? rows : new[]
        {
            Row("a", "Asha Patil", In, due: 12000, role: "cashier"),
            Row("b", "Bala More", advance: 500),
            Row("c", "Chitra Jadhav", Absent),
            Row("d", "Dev Pawar", Out),
        });
        var tab = harness.Tab();
        await tab.ShowAsync(AllStores);
        return (tab, harness);
    }

    private static IEnumerable<StaffAction> Offered(StaffOverviewRow row, params string[] rights) =>
        StaffActionRules.For(row, new StaffRights(new CreditPermissions(rights: rights))).Select(a => a.Action);

    // ── Which actions, for whom ────────────────────────────────────
    [Fact]
    public void WithOnlyTheReadRights_NothingThatWritesIsOffered()
    {
        var offered = Offered(Row("a", "Asha", In, due: 100, advance: 50),
            AppModules.Staff, AppModules.StaffAttendance, AppModules.CashAdvances);

        Assert.Empty(offered);
    }

    [Theory]
    [InlineData("staff_attendance:create", new[] { StaffAction.MarkPresent, StaffAction.MarkAbsent })]
    [InlineData("cash_advances:create", new[] { StaffAction.GiveAdvance })]
    [InlineData("staff_salary:update", new[] { StaffAction.PaySalary, StaffAction.ReceiveBack, StaffAction.PayWithGoods })]
    [InlineData("staff_incentive:create", new[] { StaffAction.GiveBonus, StaffAction.SetIncentive })]
    [InlineData("staff:update", new[] { StaffAction.Edit, StaffAction.Deactivate })]
    public void EachRight_OffersItsOwnActions(string right, StaffAction[] expected)
    {
        var parts = right.Split(':');
        var module = parts[0] switch
        {
            "staff_attendance" => AppModules.StaffAttendance,
            "cash_advances" => AppModules.CashAdvances,
            "staff_salary" => AppModules.StaffSalary,
            "staff_incentive" => AppModules.StaffIncentive,
            _ => AppModules.Staff,
        };

        Assert.Equal(expected, Offered(Row("a", "Asha", due: 100, advance: 50), $"{module}:{parts[1]}"));
    }

    [Fact]
    public void SomeoneWhoLeft_CanOnlyBeSettledEditedAndReactivated()
    {
        var row = Row("a", "Asha", due: 100, advance: 50, left: true);

        var offered = StaffActionRules.For(row, new StaffRights(new CreditPermissions(superAdmin: true)))
            .Select(a => a.Action);

        Assert.Equal(new[]
        {
            StaffAction.PaySalary, StaffAction.ReceiveBack, StaffAction.PayWithGoods, StaffAction.Edit,
            StaffAction.Reactivate, StaffAction.PrintLastSlip,
        }, offered);
    }

    [Theory]
    [InlineData(AttendanceBoardRow.NotMarked, 500, StaffAction.MarkPresent)]
    [InlineData(Absent, 0, StaffAction.MarkPresent)]
    [InlineData(In, 500, StaffAction.PaySalary)]
    [InlineData(In, 0, StaffAction.CheckOut)]
    [InlineData(Out, 500, StaffAction.PaySalary)]
    public void TheRowButton_IsTheNextSensibleStep(string state, decimal due, StaffAction expected)
    {
        var next = StaffActionRules.NextStep(Row("a", "Asha", state, due),
            new StaffRights(new CreditPermissions(superAdmin: true)));

        Assert.Equal(expected, next!.Action);
    }

    [Fact]
    public void CheckedOutWithNothingDue_HasNoRowButton() =>
        Assert.Null(StaffActionRules.NextStep(Row("a", "Asha", Out), new StaffRights(new CreditPermissions(superAdmin: true))));

    [Fact]
    public void WithoutAReadRight_TheServerSendsNoFigures_AndTheListStillLoads()
    {
        const string reply = """
            {"today":"2026-12-31",
             "totals":{"staff":1,"present":null,"absent":null,"notMarked":null,"checkedOut":null,"earnedSoFar":null,
                       "salaryDue":null,"salaryDueCount":null,"advance":null,"advanceCount":null},
             "rows":[{"staff":{"_id":"a","name":"Asha","status":"active"},"today":null,
                      "cycle":{"periodStart":"2026-12-16","periodEnd":"2027-01-14","dueDate":"2027-01-15","dayNumber":16,
                               "days":30,"present":null,"absent":null,"earned":null},"salaryDue":null,"advance":null}]}
            """;

        var overview = System.Text.Json.JsonSerializer.Deserialize<StaffOverview>(reply)!;

        Assert.Null(overview.Totals.Present);
        Assert.Null(Assert.Single(overview.Rows).Cycle!.Present);
    }

    [Fact]
    public void ThePanel_ShowsTheDailyActions_AndNoActionIsLost()
    {
        var item = new StaffListItem(Row("a", "Asha", In, due: 100, advance: 50), new StaffRights(new CreditPermissions(superAdmin: true)), showStore: true);

        Assert.Equal(new[] { StaffAction.MarkAbsent, StaffAction.CheckOut, StaffAction.PaySalary, StaffAction.GiveAdvance, StaffAction.ReceiveBack },
            item.DailyActions.Select(a => a.Action));
        Assert.Equal(item.Actions.Count, item.DailyActions.Count + item.OtherActions.Count);
        Assert.True(item.HasOtherActions);
    }

    [Fact]
    public void ASalaryLeftOnlyToSettle_CanStillBePaid()
    {
        var item = new StaffListItem(Row("a", "Asha", In, due: 0, salaryId: "s1"),
            new StaffRights(new CreditPermissions(superAdmin: true)), showStore: true);

        Assert.Equal(StaffAction.PaySalary, item.NextStep!.Action);
        Assert.Contains("to settle", item.DueNote);
    }

    // ── Tab: tiles, filters, selection ─────────────────────────────
    [Fact]
    public async Task Tiles_CountAndFilterTheTable_AndClickingAgainShowsEveryone()
    {
        var (tab, _) = await Loaded();

        Assert.Equal("2 / 4", tab.PresentText);
        Assert.Equal("1", tab.AbsentText);
        Assert.Equal("₹12,000.00", tab.SalaryDueText);
        Assert.Equal("1 person", tab.AdvanceNote);

        tab.ToggleTileCommand.Execute(StaffTile.Present);
        Assert.Equal(new[] { "Asha Patil", "Dev Pawar" }, tab.Rows.Select(r => r.Name));
        tab.ToggleTileCommand.Execute(StaffTile.SalaryDue);
        Assert.Equal("Asha Patil", Assert.Single(tab.Rows).Name);
        tab.ToggleTileCommand.Execute(StaffTile.SalaryDue);
        Assert.Equal(4, tab.Rows.Count);
    }

    [Fact]
    public async Task SearchAndRole_FilterWithoutReadingAgain()
    {
        var (tab, harness) = await Loaded();

        await tab.ShowAsync(new StaffHubFilter(null, "bala"));
        Assert.Equal("Bala More", Assert.Single(tab.Rows).Name);
        await tab.ShowAsync(AllStores);
        tab.Role = tab.RoleOptions.Single(o => o.Value == "cashier");
        Assert.Equal("Asha Patil", Assert.Single(tab.Rows).Name);
        await tab.ShowAsync(new StaffHubFilter(null, "nobody"));

        Assert.Single(harness.Overview.Loads);
        Assert.Equal("Nobody matches these filters.", tab.EmptyText);
    }

    [Fact]
    public async Task AStoreOrStatusChange_ReadsAgain()
    {
        var (tab, harness) = await Loaded();

        await tab.ShowAsync(new StaffHubFilter("s1", string.Empty));
        tab.Status = tab.StatusOptions.Single(o => o.Value == StaffHub.StatusLeft);

        Assert.Equal(new (string?, string)[] { (null, "active"), ("s1", "active"), ("s1", "left") }, harness.Overview.Loads);
    }

    [Fact]
    public async Task Refresh_KeepsTheSelectedPerson()
    {
        var (tab, _) = await Loaded();
        tab.SelectedItem = tab.Rows[2];

        await tab.RefreshAsync();

        Assert.Equal("c", tab.SelectedItem!.Id);
        Assert.Equal("c", tab.Panel.Item!.Id);
    }

    [Fact]
    public async Task AFailedLoad_SaysSoAndCanBeTriedAgain()
    {
        var harness = new StaffHubHarness();
        harness.Overview.Error = new InvalidOperationException("Server unreachable");
        var tab = harness.Tab();

        await tab.ShowAsync(AllStores);
        Assert.Contains("Server unreachable", tab.LoadError);

        harness.Overview.Error = null;
        harness.Load(Row("a", "Asha"));
        await tab.ShowAsync(AllStores);

        Assert.Empty(tab.LoadError);
        Assert.Single(tab.Rows);
    }

    [Fact]
    public async Task HidingThePanel_IsRemembered()
    {
        var harness = new StaffHubHarness();
        var preferences = harness.Preferences();
        var tab = harness.Tab(preferences);
        Assert.True(tab.IsPanelOpen);

        tab.TogglePanelCommand.Execute(null);

        Assert.False(harness.Tab(preferences).IsPanelOpen);
        await Task.CompletedTask;
    }

    // ── Every action ───────────────────────────────────────────────
    private static async Task Run(StaffOverviewTabViewModel tab, string staffId, StaffAction action) =>
        await tab.RunActionCommand.ExecuteAsync(new StaffActionItem(action, StaffActionRules.Label(action), staffId));

    [Fact]
    public async Task MarkPresent_SendsItAndReadsTheListAgain()
    {
        var (tab, harness) = await Loaded();
        var changed = 0;
        tab.Changed += () => changed++;

        await Run(tab, "b", StaffAction.MarkPresent);

        Assert.Equal(("b", AttendanceDayCodes.Present), (harness.Staff.Marks[0].StaffId, harness.Staff.Marks[0].Status));
        Assert.Equal(2, harness.Overview.Loads.Count);
        Assert.Equal(1, changed);
    }

    [Theory]
    [InlineData(StaffAction.CheckOut)]
    [InlineData(StaffAction.MarkAbsent)]
    public async Task UndoingACheckIn_AsksFirst(StaffAction action)
    {
        var (tab, harness) = await Loaded();
        harness.Dialogs.ConfirmAnswer = false;

        await Run(tab, "a", action);

        Assert.Single(harness.Dialogs.Questions);
        Assert.Empty(harness.Staff.Marks);
        Assert.Empty(harness.Staff.CheckOuts);

        harness.Dialogs.ConfirmAnswer = true;
        await Run(tab, "a", action);

        Assert.Equal(1, harness.Staff.Marks.Count + harness.Staff.CheckOuts.Count);
    }

    [Fact]
    public async Task WindowActions_OpenTheirWindowForThatPerson()
    {
        var harness = new StaffHubHarness();
        harness.Balances.Add(new StaffBalance { StaffId = "b", Name = "Bala More", Credit = 500 });
        var (tab, _) = await Loaded(harness);
        var dialogs = harness.Dialogs;

        foreach (var action in new[]
        {
            StaffAction.PaySalary, StaffAction.GiveAdvance, StaffAction.ReceiveBack, StaffAction.PayWithGoods,
            StaffAction.GiveBonus, StaffAction.SetIncentive, StaffAction.Edit, StaffAction.Deactivate,
        })
            await Run(tab, "b", action);

        Assert.Equal("b", Assert.Single(dialogs.Pays).Staff.Id);
        Assert.Equal("b", Assert.Single(dialogs.Advances).Id);
        Assert.Equal(new[] { (true, false), (false, true) }, dialogs.Settlements.Select(s => (s.Receive, s.Goods)));
        Assert.Equal("b", Assert.Single(dialogs.Bonuses).Id);
        Assert.Equal("b", Assert.Single(dialogs.Incentives)!.Id);
        Assert.Equal("b", Assert.Single(dialogs.Forms)!.Id);
        Assert.Equal("b", Assert.Single(dialogs.Deactivations).Id);
        Assert.Equal(9, harness.Overview.Loads.Count); // first load + one after each window
    }

    [Fact]
    public async Task ReceiveBack_WithNoAdvanceLeft_OpensNoWindow()
    {
        var harness = new StaffHubHarness();
        harness.Balances.Add(new StaffBalance { StaffId = "b" });
        var (tab, _) = await Loaded(harness);

        await Run(tab, "b", StaffAction.ReceiveBack);

        Assert.Empty(harness.Dialogs.Settlements);
        Assert.Equal(StaffSettlementConstants.NoCredit, Assert.Single(harness.Dialogs.Messages));
    }

    [Fact]
    public async Task PayWindow_AskingForAnAdvance_OpensTheAdvanceWindow()
    {
        var (tab, harness) = await Loaded();
        harness.Dialogs.PayOutcome = StaffPayOutcome.AdvanceRequested;

        await Run(tab, "b", StaffAction.PaySalary);

        Assert.Equal("b", Assert.Single(harness.Dialogs.Advances).Id);
    }

    [Fact]
    public async Task ClosingThePayWindowUntouched_ReadsNothingAgain()
    {
        var (tab, harness) = await Loaded();
        harness.Dialogs.PayOutcome = StaffPayOutcome.None;

        await Run(tab, "a", StaffAction.PaySalary);

        Assert.Single(harness.Overview.Loads);
    }

    [Fact]
    public async Task Reactivate_CanSendTheUserToThePendingSalary()
    {
        var (tab, harness) = await Loaded(null, Row("a", "Asha", left: true));
        harness.Dialogs.ReactivateResult = new StaffReactivation(false, true, new DateTime(2027, 1, 1));
        DateTime? month = null;
        tab.SalaryRequested += m => month = m;

        await Run(tab, "a", StaffAction.Reactivate);

        Assert.Equal(new DateTime(2027, 1, 1), month);
    }

    [Fact]
    public async Task PrintLastSlip_SkipsCancelledOnes_AndSaysWhenThereIsNone()
    {
        var (tab, harness) = await Loaded();

        await Run(tab, "a", StaffAction.PrintLastSlip);
        Assert.Contains("No salary", Assert.Single(harness.Dialogs.Messages));

        var slip = new StaffSalary { Id = "good", Status = "paid" };
        harness.Staff.Salaries.Add(new StaffSalary { Id = "bad", Status = StaffEnums.StateCancelled });
        harness.Staff.Salaries.Add(slip);
        harness.Staff.OnSalary = _ => slip;

        await Run(tab, "a", StaffAction.PrintLastSlip);

        Assert.Equal("good", Assert.Single(harness.Dialogs.Slips).Id);
    }

    [Fact]
    public async Task AnActionTheUserMayNotDo_DoesNothing()
    {
        var harness = new StaffHubHarness { Permissions = new CreditPermissions(rights: new[] { AppModules.Staff }) };
        var (tab, _) = await Loaded(harness);

        await Run(tab, "b", StaffAction.MarkPresent);
        await Run(tab, "b", StaffAction.GiveAdvance);

        Assert.Empty(harness.Staff.Marks);
        Assert.Empty(harness.Dialogs.Advances);
    }

    // ── Hub ────────────────────────────────────────────────────────
    [Fact]
    public async Task Hub_ShowsOnlyTheTabsTheUserMaySee()
    {
        var harness = new StaffHubHarness
        {
            Permissions = new CreditPermissions(rights: new[] { AppModules.StaffAttendance }),
        };
        var hub = harness.Hub();
        await hub.InitCommand.ExecuteAsync(null);

        Assert.False(hub.ShowStaffTab);
        Assert.True(hub.ShowAttendanceTab);
        Assert.False(hub.ShowSalaryTab);
        Assert.False(hub.ShowMoneyTab);
        Assert.False(hub.CanAddStaff);
        Assert.Equal(StaffHubViewModel.AttendanceIndex, hub.SelectedTabIndex);
        Assert.True(StaffHubViewModel.CanOpen(harness.Permissions));
        Assert.False(StaffHubViewModel.CanOpen(new CreditPermissions(rights: Array.Empty<string>())));
    }

    [Theory]
    [InlineData("StaffList", StaffHubViewModel.StaffIndex)]
    [InlineData("StaffSettlement", StaffHubViewModel.StaffIndex)]
    [InlineData("StaffAttendance", StaffHubViewModel.AttendanceIndex)]
    [InlineData("StaffSalary", StaffHubViewModel.SalaryIndex)]
    [InlineData("StaffIncentive", StaffHubViewModel.SalaryIndex)]
    [InlineData("StaffBonus", StaffHubViewModel.MoneyIndex)]
    public async Task Hub_OldScreenNames_OpenTheirTab(string navKey, int index)
    {
        var hub = new StaffHubHarness().Hub();

        hub.Open(navKey);
        await hub.InitCommand.ExecuteAsync(null);

        Assert.Equal(index, hub.SelectedTabIndex);
        if (navKey == "StaffIncentive") Assert.Equal(StaffSalaryViewModel.IncentivesTab, hub.Salary.SelectedTabIndex);
    }

    [Fact]
    public async Task Hub_StoreAndSearch_ReachTheOpenTab()
    {
        var harness = new StaffHubHarness();
        harness.Stores.Add(new Store { Id = "s1", Name = "Sangamner" });
        var hub = harness.Hub();
        await hub.InitCommand.ExecuteAsync(null);

        hub.SelectedStore = hub.Stores.Single(s => s.Id == "s1");
        hub.Search = "  asha ";
        hub.Open("StaffSalary");

        Assert.Equal(new StaffHubFilter("s1", "asha"), hub.Filter);
        Assert.Equal("s1", harness.Overview.Loads[^1].StoreId);
        Assert.Equal("asha", hub.Salary.Search);
    }

    [Fact]
    public async Task Hub_AStoreUser_HasNoStorePicker()
    {
        var hub = new StaffHubHarness { OwnStoreId = "s1" }.Hub();

        await hub.InitCommand.ExecuteAsync(null);

        Assert.False(hub.ShowStorePicker);
        Assert.Null(hub.Filter.StoreId);
    }

    [Fact]
    public async Task Hub_ASaveOnOneTab_RefreshesAnotherWhenItIsOpenedAgain()
    {
        var harness = new StaffHubHarness();
        harness.Load(Row("a", "Asha"));
        var hub = harness.Hub();
        await hub.InitCommand.ExecuteAsync(null);
        hub.Open("StaffSalary");
        hub.Open("StaffList");
        var loads = harness.Staff.BoardLoads;

        hub.Open("StaffSalary");
        Assert.Equal(loads, harness.Staff.BoardLoads); // nothing saved: nothing read again
        hub.Open("StaffList");
        await Run(hub.Overview, "a", StaffAction.MarkPresent);
        hub.Open("StaffSalary");

        Assert.Equal(loads + 1, harness.Staff.BoardLoads);
    }

    [Fact]
    public async Task Hub_EnterInSearch_MarksThePersonPresentAndClearsTheBox()
    {
        var harness = new StaffHubHarness();
        var hub = harness.Hub();
        await hub.InitCommand.ExecuteAsync(null);

        hub.Search = "chetan";
        await hub.SearchEnterCommand.ExecuteAsync(null);
        Assert.Empty(harness.AttendanceStaff.Marks); // only on the Attendance tab

        hub.Open("StaffAttendance");
        await hub.SearchEnterCommand.ExecuteAsync(null);

        Assert.Equal("present", Assert.Single(harness.AttendanceStaff.Marks).Status);
        Assert.Equal(string.Empty, hub.Search);
    }

    [Fact]
    public async Task Hub_AddStaff_SavesAndReadsAgain()
    {
        var harness = new StaffHubHarness();
        var hub = harness.Hub();
        await hub.InitCommand.ExecuteAsync(null);
        var loads = harness.Overview.Loads.Count;

        await hub.AddStaffCommand.ExecuteAsync(null);

        Assert.Null(Assert.Single(harness.Dialogs.Forms));
        Assert.Equal(loads + 1, harness.Overview.Loads.Count);
    }
}
