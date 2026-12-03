using POS.Client.Helpers;
using POS.Client.Models;
using Xunit;

namespace POS.Client.Tests.Billing;

public class DepositAccountSelectorTests
{
    private static Account Acc(string id, string? storeId, string name = "", bool system = false, string type = "cash") => new()
    {
        Id = id, Type = type, Name = string.IsNullOrEmpty(name) ? id : name, IsSystem = system,
        Store = storeId == null ? null : new PopulatedRef { Id = storeId, Name = storeId },
    };

    [Fact]
    public void EmptyList_ReturnsNull() => Assert.Null(DepositAccountSelector.Pick(new List<Account>(), "x", "s1"));

    [Fact]
    public void RememberedInScope_Wins()
    {
        var list = new List<Account> { Acc("own", "s1"), Acc("ho", null), Acc("mem", "s1") };
        Assert.Equal("mem", DepositAccountSelector.Pick(list, "mem", "s1")!.Id);
    }

    [Fact]
    public void RememberedHeadOffice_IsValidForStore()
    {
        var list = new List<Account> { Acc("own", "s1"), Acc("ho", null) };
        Assert.Equal("ho", DepositAccountSelector.Pick(list, "ho", "s1")!.Id);
    }

    [Fact]
    public void RememberedOtherStoreDrawer_IsIgnored()
    {
        // A store must never default to another store's drawer (refund dialog scope bug).
        var list = new List<Account> { Acc("other", "s2"), Acc("own", "s1") };
        Assert.Equal("own", DepositAccountSelector.Pick(list, "other", "s1")!.Id);
    }

    [Fact]
    public void CentralScope_IgnoresStoreDrawerMemory_PrefersSystemHeadOffice()
    {
        var list = new List<Account> { Acc("store", "s1"), Acc("WEB-shop", null, "WEB-shop"), Acc("ho", null, "Cash in Hand", system: true) };
        Assert.Equal("ho", DepositAccountSelector.Pick(list, "store", null)!.Id);
    }

    [Fact]
    public void NoMemory_StoreOwnBeforeFirst()
    {
        var list = new List<Account> { Acc("ho", null), Acc("own", "s1") };
        Assert.Equal("own", DepositAccountSelector.Pick(list, null, "s1")!.Id);
    }

    [Fact]
    public void NoMemory_NoOwn_FirstNonWebAccount()
    {
        var list = new List<Account> { Acc("w", "s9", "WEB-store"), Acc("x", "s9", "Drawer") };
        Assert.Equal("x", DepositAccountSelector.Pick(list, null, "s1")!.Id);
    }

    [Theory]
    [InlineData(null, null, true)]
    [InlineData(null, "s1", false)]
    [InlineData("s1", null, true)]
    [InlineData("s1", "s1", true)]
    [InlineData("s1", "s2", false)]
    public void InScope_Rules(string? billStore, string? accountStore, bool expected) =>
        Assert.Equal(expected, DepositAccountSelector.InScope(Acc("a", accountStore), billStore));
}
