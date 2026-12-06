using System.Text.Json;
using POS.Client.Models;
using Xunit;

namespace POS.Client.Tests.Expenses;

public class SettlementAccountRefTests
{
    [Fact]
    public void PopulatedAccount_ShowsNameLast4AndType()
    {
        var s = JsonSerializer.Deserialize<ExpenseSettlement>(
            "{\"type\":\"bank\",\"cashBankAccountId\":{\"_id\":\"a1\",\"name\":\"Central Bank Account\",\"type\":\"bank\",\"accountNumber\":\"12345L-01\"}}")!;
        Assert.Equal("Central Bank Account ····L-01 · Bank", s.AccountDisplay);
    }

    [Fact]
    public void BareIdString_DoesNotThrow()
    {
        var s = JsonSerializer.Deserialize<ExpenseSettlement>("{\"type\":\"cash\",\"cashBankAccountId\":\"a1\"}")!;
        Assert.Equal("a1", s.CashBankAccount!.Id);
    }

    [Fact]
    public void Exchange_ShowsGoods_WhenNoAccount()
    {
        var s = JsonSerializer.Deserialize<ExpenseSettlement>("{\"type\":\"exchange\",\"cashBankAccountId\":null}")!;
        Assert.Equal("Goods (no money)", s.AccountDisplay);
    }
}
