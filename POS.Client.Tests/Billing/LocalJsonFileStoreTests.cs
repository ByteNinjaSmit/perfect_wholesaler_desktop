using System.IO;
using POS.Client.Services.LocalStore;
using Xunit;

namespace POS.Client.Tests.Billing;

public class LocalJsonFileStoreTests
{
    private sealed class Pref
    {
        public string? CashAccountId { get; set; }
        public string? BankAccountId { get; set; }
    }

    [Fact]
    public void Read_MissingFile_ReturnsNew()
    {
        using var dir = new TempFolder();
        var store = new LocalJsonFileStore("none.json", dir.Path);
        Assert.Empty(store.Read<Dictionary<string, Pref>>());
    }

    [Fact]
    public void Write_ThenRead_RoundTrips()
    {
        using var dir = new TempFolder();
        var store = new LocalJsonFileStore("a.json", dir.Path);
        store.Write(new Dictionary<string, Pref> { ["s1"] = new() { CashAccountId = "c1" } });

        var map = store.Read<Dictionary<string, Pref>>();
        Assert.Equal("c1", map["s1"].CashAccountId);
        Assert.False(File.Exists(store.FilePath + ".tmp"));   // atomic write cleaned up
    }

    [Fact]
    public void Read_CorruptFile_TreatedAsEmpty()
    {
        using var dir = new TempFolder();
        var store = new LocalJsonFileStore("bad.json", dir.Path);
        File.WriteAllText(store.FilePath, "{ not json");
        Assert.Empty(store.Read<Dictionary<string, Pref>>());
    }

    [Fact]
    public void Update_ReadModifyWrite_KeepsOtherKeys()
    {
        using var dir = new TempFolder();
        var store = new LocalJsonFileStore("u.json", dir.Path);
        store.Update<Dictionary<string, Pref>>(m => m["a"] = new Pref { CashAccountId = "1" });
        store.Update<Dictionary<string, Pref>>(m => m["b"] = new Pref { BankAccountId = "2" });

        var map = store.Read<Dictionary<string, Pref>>();
        Assert.Equal("1", map["a"].CashAccountId);
        Assert.Equal("2", map["b"].BankAccountId);
    }

    [Fact]
    public void Update_ConcurrentWriters_LoseNothing()
    {
        using var dir = new TempFolder();
        var store = new LocalJsonFileStore("c.json", dir.Path);
        Parallel.For(0, 40, i => store.Update<Dictionary<string, Pref>>(m => m["k" + i] = new Pref { CashAccountId = i.ToString() }));
        Assert.Equal(40, store.Read<Dictionary<string, Pref>>().Count);
    }

    [Fact]
    public void Write_KeepsLegacyDepositShape()
    {
        // deposit-accounts.json must stay { "<storeId>": { "CashAccountId", "BankAccountId" } }.
        using var dir = new TempFolder();
        var store = new LocalJsonFileStore("deposit.json", dir.Path);
        store.Write(new Dictionary<string, Pref> { ["__central__"] = new() { CashAccountId = "c", BankAccountId = "b" } });
        var json = File.ReadAllText(store.FilePath);
        Assert.Contains("\"__central__\"", json);
        Assert.Contains("\"CashAccountId\": \"c\"", json);
        Assert.Contains("\"BankAccountId\": \"b\"", json);
    }
}
