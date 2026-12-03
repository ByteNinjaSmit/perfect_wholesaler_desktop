using System.IO;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.LocalStore;
using POS.Client.Services.Preferences;
using Xunit;

namespace POS.Client.Tests.Billing;

public class FirmSelectionResolverTests
{
    private static readonly List<Store> Stores = new()
    {
        new() { Id = "a", Name = "Store A" },
        new() { Id = "b", Name = "Store B" },
    };

    private static string Key(Store s) => FirmOptionKeys.Store(s.Id);

    [Fact]
    public void RememberedInList_IsSelected()
        => Assert.Equal("b", FirmSelectionResolver.Resolve(Stores, Key, "store:b", Stores[0])!.Id);

    [Fact]
    public void RememberedRemovedOrDeactivated_FallsBackToDefault()
        => Assert.Equal("a", FirmSelectionResolver.Resolve(Stores, Key, "store:zzz", Stores[0])!.Id);

    [Fact]
    public void NoMemory_FallsBackToDefault()
        => Assert.Equal("a", FirmSelectionResolver.Resolve(Stores, Key, null, Stores[0])!.Id);

    [Fact]
    public void EmptyList_ReturnsFallback()
        => Assert.Null(FirmSelectionResolver.Resolve(new List<Store>(), Key, "store:a", null));

    [Fact]
    public void WarehouseKey_DoesNotMatchStore()
        => Assert.Equal("a", FirmSelectionResolver.Resolve(Stores, Key, FirmOptionKeys.Warehouse("b"), Stores[0])!.Id);

    // ── UserScopeKey ──

    [Fact]
    public void ScopeKey_IncludesHostUserRoleStore_LowerCased()
    {
        var user = new UserInfo { Username = "Ravi", Role = "Super_Admin" };
        Assert.Equal("api.x.in/api/v1|ravi|super_admin|-", UserScopeKey.For(user, "https://API.x.in/api/v1/"));
    }

    [Fact]
    public void ScopeKey_NoUser_IsEmpty() => Assert.Equal(string.Empty, UserScopeKey.For(null, "http://h"));

    [Fact]
    public void ScopeKey_DiffersPerUserAndHost()
    {
        var a = new UserInfo { Username = "u1", Role = "manager", StoreId = "s1" };
        var b = new UserInfo { Username = "u2", Role = "manager", StoreId = "s1" };
        Assert.NotEqual(UserScopeKey.For(a, "http://h"), UserScopeKey.For(b, "http://h"));
        Assert.NotEqual(UserScopeKey.For(a, "http://dev"), UserScopeKey.For(a, "http://prod"));
    }

    // ── FirmSelectionStore ──

    [Fact]
    public void Store_RememberThenGet_PerScreen()
    {
        using var dir = new TempFolder();
        var scope = new FakeScopeKey();
        var store = new FirmSelectionStore(scope, new LocalJsonFileStore("firm.json", dir.Path), () => DateTime.UtcNow);

        store.Remember(FirmSelectionScreens.SaleInvoice, "store:b");
        store.Remember(FirmSelectionScreens.SaleReturn, "warehouse:w");

        Assert.Equal("store:b", store.GetLast(FirmSelectionScreens.SaleInvoice));
        Assert.Equal("warehouse:w", store.GetLast(FirmSelectionScreens.SaleReturn));
        Assert.Null(store.GetLast(FirmSelectionScreens.FranchiseSale));
    }

    [Fact]
    public void Store_OtherUser_SeesNothing()
    {
        using var dir = new TempFolder();
        var scope = new FakeScopeKey { Current = "h|admin|super_admin|-" };
        var file = new LocalJsonFileStore("firm.json", dir.Path);
        var store = new FirmSelectionStore(scope, file, () => DateTime.UtcNow);
        store.Remember(FirmSelectionScreens.SaleInvoice, "store:b");

        scope.Current = "h|other|super_admin|-";
        Assert.Null(store.GetLast(FirmSelectionScreens.SaleInvoice));
    }

    [Fact]
    public void Store_SignedOut_NoReadNoWrite()
    {
        using var dir = new TempFolder();
        var file = new LocalJsonFileStore("firm.json", dir.Path);
        var store = new FirmSelectionStore(new FakeScopeKey { Current = string.Empty }, file, () => DateTime.UtcNow);
        store.Remember(FirmSelectionScreens.SaleInvoice, "store:b");
        Assert.Null(store.GetLast(FirmSelectionScreens.SaleInvoice));
        Assert.False(File.Exists(file.FilePath));
    }

    [Fact]
    public void Store_CorruptFile_ReadsAsEmpty()
    {
        using var dir = new TempFolder();
        var file = new LocalJsonFileStore("firm.json", dir.Path);
        File.WriteAllText(file.FilePath, "garbage");
        var store = new FirmSelectionStore(new FakeScopeKey(), file, () => DateTime.UtcNow);
        Assert.Null(store.GetLast(FirmSelectionScreens.SaleInvoice));

        store.Remember(FirmSelectionScreens.SaleInvoice, "store:a");   // recovers
        Assert.Equal("store:a", store.GetLast(FirmSelectionScreens.SaleInvoice));
    }

    [Fact]
    public void Store_FileShape_UsesSpecKeys()
    {
        using var dir = new TempFolder();
        var file = new LocalJsonFileStore("firm.json", dir.Path);
        new FirmSelectionStore(new FakeScopeKey { Current = "k" }, file, () => DateTime.UtcNow)
            .Remember(FirmSelectionScreens.FranchiseSale, "store:z");
        var json = File.ReadAllText(file.FilePath);
        Assert.Contains("\"k|franchise-sale\"", json);
        Assert.Contains("\"optionKey\": \"store:z\"", json);
        Assert.Contains("\"savedAtUtc\"", json);
    }
}
