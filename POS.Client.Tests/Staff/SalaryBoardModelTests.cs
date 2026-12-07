using System.Text.Json;
using System.Text.Json.Serialization;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.ViewModels;
using Xunit;

namespace POS.Client.Tests.Staff;

public class SalaryBoardModelTests
{
    private const string BoardJson = """
    { "month": "2027-03", "today": "2027-03-20", "isCurrentMonth": true,
      "stats": { "staffCount": 7, "totalPayable": 81000, "paid": 30000, "remaining": 51000, "estimatedNotGenerated": 22000,
                 "counts": { "paid": 2, "partial": 1, "pending": 2, "notGenerated": 2, "nothingDue": 0 } },
      "olderOutstanding": { "count": 1, "amount": 4500, "oldestMonth": "2027-01" },
      "rows": [ { "rowKey": "a:2027-02-15",
                  "staff": { "_id": "a", "name": "Ravi", "staffCode": "S1", "role": "salesman", "storeId": null,
                             "storeName": null, "status": "inactive", "exitDate": "2027-03-16T00:00:00.000Z",
                             "payBasis": "monthly", "salaryAmount": 15000, "dailyRate": 0 },
                  "periodStart": "2027-02-15", "periodEnd": "2027-03-16", "dueDate": "2027-03-17", "isFinal": false,
                  "presentDays": 22, "absentDays": 6, "payableDays": 22, "perDayRate": 500, "state": "not_generated",
                  "salaryId": null, "amount": 11000, "isEstimate": true, "amountPaid": 0, "amountDue": 11000,
                  "locked": false, "lastPaidAt": null, "paymentMode": "",
                  "policy": { "canGenerate": true, "canRegenerate": false, "canPay": false,
                              "canCancel": false, "canPrint": false, "canLock": false } } ],
      "running": [ { "staff": { "_id": "a", "name": "Ravi" }, "periodStart": "2027-03-17", "periodEnd": "2027-04-15",
                     "dueDate": "2027-04-16", "dayNumber": 4, "presentSoFar": 3, "earnedSoFar": 1500 } ] }
    """;

    [Fact]
    public void Board_DeserializesContractSample()
    {
        var board = JsonSerializer.Deserialize<SalaryBoard>(BoardJson)!;

        Assert.Equal(2, board.Stats.Counts.NotGenerated);
        Assert.True(board.Stats.HasEstimate);
        Assert.Equal("2027-01", board.OlderOutstanding!.OldestMonth);
        var row = Assert.Single(board.Rows);
        Assert.True(row.Staff.IsLeft);
        Assert.False(row.IsGenerated);
        Assert.Equal(4, Assert.Single(board.Running).DayNumber);
    }

    [Fact]
    public void ApplyRights_NeedsBothPolicyAndPermission()
    {
        var row = JsonSerializer.Deserialize<SalaryBoard>(BoardJson)!.Rows[0];

        Assert.False(row.ApplyRights(canCreate: false, canUpdate: true).ShowGenerate);
        Assert.True(row.ApplyRights(canCreate: true, canUpdate: false).ShowGenerate);
        Assert.False(row.ShowPay);
        Assert.False(row.ShowPayments);
    }

    [Fact]
    public void NothingDue_HasItsOwnLabel_AndSettlesZero()
    {
        var row = new SalaryBoardRow { State = StaffEnums.StateNothingDue };

        Assert.NotEqual(StaffEnums.SalaryStateLabel(StaffEnums.StatePending), row.StateLabel);
        Assert.Equal("Settle ₹0", row.PayLabel);
    }

    [Fact]
    public void LegacySalary_CountsHalfDayAsPresent_AndLeaveAsAbsent()
    {
        var salary = new StaffSalary { DaysWorked = 20, DaysHalf = 2, DaysAbsent = 3, DaysLeave = 1 };

        Assert.Equal(22, salary.PresentDaysDisplay);
        Assert.Equal(4, salary.AbsentDaysDisplay);
    }

    [Theory]
    [InlineData("present", null, AttendanceBoardRow.CheckedIn)]
    [InlineData("present", "2027-03-20T12:00:00.000Z", AttendanceBoardRow.CheckedOut)]
    [InlineData("absent", null, AttendanceBoardRow.MarkedAbsent)]
    public void BoardRow_StateFollowsTheRecord(string status, string? checkOutAt, string expected)
        => Assert.Equal(expected, AttendanceBoardRow.StateFor(status, checkOutAt));

    [Theory]
    [InlineData(CashEnums.AccountCash, "drawer")]
    [InlineData("upi", "bank,upi")]
    [InlineData("bank_transfer", "bank,upi")]
    public void PayAccounts_FollowThePaymentMode(string mode, string expected)
    {
        var accounts = new[]
        {
            new Account { Id = "drawer", Type = CashEnums.AccountCash },
            new Account { Id = "bank", Type = CashEnums.AccountBank },
            new Account { Id = "upi", Type = CashEnums.AccountUpi },
        };

        Assert.Equal(expected, string.Join(",", PaySalaryViewModel.AccountsFor(accounts, mode, null).Select(a => a.Id)));
    }

    [Fact]
    public void Requests_OmitNulls()
    {
        var options = new JsonSerializerOptions { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

        var generate = JsonSerializer.Serialize(new GenerateSalaryRequest { StaffId = "a" }, options);
        var pay = JsonSerializer.Serialize(new PaySalaryRequest { PaymentMode = "cash" }, options);

        Assert.DoesNotContain("null", generate);
        Assert.DoesNotContain("null", pay);
    }
}
