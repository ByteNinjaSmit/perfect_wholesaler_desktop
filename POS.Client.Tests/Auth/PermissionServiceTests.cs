using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using Xunit;

namespace POS.Client.Tests.Auth;

public class PermissionServiceTests
{
    private sealed class StubAuth : IAuthService
    {
        public StubAuth(UserInfo? user) => CurrentUser = user;
        public UserInfo? CurrentUser { get; }
        public bool IsAuthenticated => CurrentUser != null;
        public string? Token => "t";
        public event EventHandler<UserInfo?>? AuthStateChanged { add { } remove { } }
        public event EventHandler? SessionExpired { add { } remove { } }
        public Task<AuthResponse> LoginAsync(LoginRequest request) => throw new NotSupportedException();
        public Task<bool> RefreshTokenAsync(string? failedToken = null) => throw new NotSupportedException();
        public Task<bool> TryRestoreSessionAsync() => throw new NotSupportedException();
        public void Logout() { }
    }

    private static PermissionService For(string role, string? storeId, params string[] grantedModules)
        => new(new StubAuth(new UserInfo
        {
            Role = role,
            StoreId = storeId,
            Permissions = grantedModules.Select(m => new ModulePermission { Module = m, Create = true, Read = true, Update = true }).ToList(),
        }));

    [Fact]
    public void SuperAdmin_IsCentral_AndPassesEveryWarehouseCheck()
    {
        var p = For(AppRoles.SuperAdmin, storeId: "st1");   // even with a store id, super admin bypasses
        Assert.True(p.IsCentralUser);
        Assert.True(p.CanUseWarehouseModule(AppModules.WarehouseSales, PermissionAction.Create));
    }

    [Fact]
    public void CentralUser_WithModule_CanUseWarehouseModule()
    {
        var p = For("warehouse_operator", storeId: null, AppModules.WarehouseSales);
        Assert.True(p.IsCentralUser);
        Assert.True(p.CanUseWarehouseModule(AppModules.WarehouseSales, PermissionAction.Create));
        Assert.True(p.CanUseWarehouseModule(AppModules.WarehouseSales, PermissionAction.Read));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NoStore_MeansCentral(string? storeId)
        => Assert.True(For("manager", storeId).IsCentralUser);

    [Fact]
    public void CentralUser_WithoutModule_IsDenied()
    {
        var p = For("accountant", storeId: null, AppModules.Sales);
        Assert.True(p.IsCentralUser);
        Assert.False(p.CanUseWarehouseModule(AppModules.WarehouseSales, PermissionAction.Read));
    }

    [Fact]
    public void StoreUser_IsDenied_EvenWhenTheRoleGrantsTheModule()
    {
        var p = For("manager", storeId: "st1", AppModules.WarehouseSales);
        Assert.False(p.IsCentralUser);
        Assert.True(p.Can(AppModules.WarehouseSales, PermissionAction.Create));          // the role grant alone passes...
        Assert.False(p.CanUseWarehouseModule(AppModules.WarehouseSales, PermissionAction.Create));   // ...the central gate does not
    }

    [Fact]
    public void NoSignedInUser_IsCentralButHasNoModuleAccess()
    {
        var p = new PermissionService(new StubAuth(null));
        Assert.False(p.CanUseWarehouseModule(AppModules.WarehouseSales, PermissionAction.Read));
    }
}
