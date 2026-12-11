using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Models.Help;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Help;
using Xunit;

namespace POS.Client.Tests.Roles;

public class SupplierVisibilityTests
{
    private sealed class StubAuth : IAuthService
    {
        public StubAuth(UserInfo user) => CurrentUser = user;
        public UserInfo? CurrentUser { get; }
        public bool IsAuthenticated => true;
        public string? Token => "t";
        public event EventHandler<UserInfo?>? AuthStateChanged { add { } remove { } }
        public event EventHandler? SessionExpired { add { } remove { } }
        public Task<AuthResponse> LoginAsync(LoginRequest request) => throw new NotSupportedException();
        public Task<bool> RefreshTokenAsync(string? failedToken = null) => throw new NotSupportedException();
        public Task<bool> TryRestoreSessionAsync() => throw new NotSupportedException();
        public void Logout() { }
    }

    private static IPermissionService For(string role, string? storeId)
        => new PermissionService(new StubAuth(new UserInfo { Role = role, StoreId = storeId }));

    [Theory]
    [InlineData("manager", null, true)]
    [InlineData("manager", "st1", false)]
    [InlineData(AppRoles.SuperAdmin, "st1", true)]
    public void CanSeeSuppliers_IsHeadOfficeOnly(string role, string? storeId, bool expected)
        => Assert.Equal(expected, For(role, storeId).CanSeeSuppliers);

    [Theory]
    [InlineData("Purchase")]
    [InlineData("PurchaseReturn")]
    [InlineData("Parties")]
    [InlineData("Users")]
    [InlineData("NewParty")]
    [InlineData("PurchaseReport")]
    [InlineData("ProductPurchaseReport")]
    [InlineData("GstReconciliation")]
    public void SupplierScreens_AreBlockedForStoreUsersOnly(string navKey)
    {
        Assert.True(SupplierScreens.IsBlocked(navKey, For("manager", "st1")));
        Assert.False(SupplierScreens.IsBlocked(navKey, For("manager", null)));
    }

    [Theory]
    [InlineData("Sales")]
    [InlineData("PartyStatement")]
    [InlineData("FranchiseReport")]
    public void CustomerAndFranchiseScreens_StayOpenToStores(string navKey)
        => Assert.False(SupplierScreens.IsBlocked(navKey, For("manager", "st1")));

    [Fact]
    public void Help_HidesSupplierSectionsFromStoreUsers()
    {
        var storeUser = new FakePermissions(false, AppModules.Purchases, AppModules.Parties, AppModules.Sales);
        var ids = HelpTestSupport.LoadEmbedded().GetSections(storeUser).Select(s => s.Id).ToList();

        Assert.Contains("sale", ids);
        Assert.Contains("reports", ids);
        Assert.DoesNotContain("purchase", ids);
        Assert.DoesNotContain("purchaseReturn", ids);
        Assert.DoesNotContain("parties", ids);
    }
}
