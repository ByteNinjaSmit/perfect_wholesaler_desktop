using System.Text.Json;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;
using Xunit;

namespace POS.Client.Tests.Roles;

public class RolePresetTests
{
    private static ModulePermission P(string module, bool c = false, bool r = false, bool u = false, bool d = false, bool x = false)
        => new() { Module = module, Create = c, Read = r, Update = u, Delete = d, Export = x };

    // ── Warehouse Operator preset ───────────────────────────────────

    [Fact]
    public void WarehouseOperator_CanSellFromWarehouse_ButHasNoStoreSalesReturnsOrCashSessions()
    {
        var preset = RolePresets.All.Single(r => r.Name == "Warehouse Operator");
        var modules = preset.Permissions.Select(p => p.Module).ToList();

        Assert.Contains(AppModules.WarehouseSales, modules);
        Assert.DoesNotContain(AppModules.Sales, modules);
        Assert.DoesNotContain(AppModules.Returns, modules);
        Assert.DoesNotContain(AppModules.CashSessions, modules);

        var ws = preset.Permissions.Single(p => p.Module == AppModules.WarehouseSales);
        Assert.True(ws.Create && ws.Read && ws.Update);
        Assert.False(ws.Delete);   // cancelling is for the manager / super admin
        Assert.Equal(modules.Count, modules.Distinct().Count());
    }

    // ── Summary builder ─────────────────────────────────────────────

    [Fact]
    public void Summary_PicksStrongestAccessPerArea_InFixedAreaOrder()
    {
        var chips = RolePermissionSummary.Build(new[]
        {
            P(AppModules.Inventory, r: true),
            P(AppModules.Products, c: true, r: true, u: true),        // Stock -> Edit
            P(AppModules.Sales, c: true, r: true, u: true, d: true),  // Sales & Billing -> Full
            P(AppModules.AuditLogs, r: true, x: true),
        });

        Assert.Equal(new[] { "Sales & Billing", "Stock", "Audit & GST" }, chips.Select(c => c.Area));
        Assert.Equal(AreaAccess.Full, chips[0].Access);
        Assert.Equal(AreaAccess.Edit, chips[1].Access);
        Assert.Equal(AreaAccess.View, chips[2].Access);
        Assert.Equal("Sales & Billing: Full", chips[0].Text);
    }

    [Fact]
    public void Summary_IgnoresEmptyRows_AndGroupsUnknownModulesAsOther()
    {
        var chips = RolePermissionSummary.Build(new[]
        {
            P(AppModules.Sales),                  // nothing granted
            P("brand_new_module", r: true),
        });

        var only = Assert.Single(chips);
        Assert.Equal("Other", only.Area);
        Assert.Equal(AreaAccess.View, only.Access);
    }

    [Fact]
    public void Summary_EmptyPermissions_YieldsNoChips() =>
        Assert.Empty(RolePermissionSummary.Build(Array.Empty<ModulePermission>()));

    [Fact]
    public void EveryRbacModule_BelongsToANamedArea()
    {
        var all = ModuleCatalog.All.Select(m => P(m.Key, r: true));
        Assert.DoesNotContain(RolePermissionSummary.Build(all), c => c.Area == "Other");
    }

    // ── Apply result mapping ────────────────────────────────────────

    [Fact]
    public void Describe_ListsCreatedNames_AndSkippedCount()
    {
        var text = RolePresetResultMapper.Describe(new ApplyRolePresetsResult
        {
            Created = { new Role { Name = "Cashier / Billing Counter" }, new Role { Name = "Accountant" } },
            Skipped = { new SkippedRolePreset { Key = "auditor", Reason = "x" } },
        });

        Assert.Contains("Added 2 role(s)", text);
        Assert.Contains("Cashier / Billing Counter, Accountant", text);
        Assert.Contains("1 already existed", text);
    }

    [Fact]
    public void Describe_AllSkipped_SaysNothingNew()
    {
        var text = RolePresetResultMapper.Describe(new ApplyRolePresetsResult
        {
            Skipped = { new SkippedRolePreset(), new SkippedRolePreset() },
        });
        Assert.StartsWith("Nothing new to add", text);
        Assert.Contains("2", text);
    }

    [Fact]
    public void Describe_NullResult_IsSafe() =>
        Assert.Equal("No response from server.", RolePresetResultMapper.Describe(null));

    // ── DTO (de)serialization against the server contract ───────────

    [Fact]
    public void PresetCatalogue_Deserializes_ServerShape()
    {
        const string json = """
        { "success": true, "message": "Success", "data": [
          { "key": "cashier", "name": "Cashier / Billing Counter", "description": "Billing counter.",
            "permissions": [ { "module": "sales", "create": true, "read": true, "update": true, "delete": false, "export": false } ],
            "created": true, "roleId": "65f0c0ffee00000000000001" },
          { "key": "auditor", "name": "Auditor (Read-only)", "description": "View only.", "permissions": [], "created": false, "roleId": null } ] }
        """;

        var resp = JsonSerializer.Deserialize<ApiResponse<List<RolePresetInfo>>>(json)!;

        Assert.True(resp.Success);
        Assert.Equal(2, resp.Data!.Count);
        Assert.True(resp.Data[0].Created);
        Assert.Equal("65f0c0ffee00000000000001", resp.Data[0].RoleId);
        Assert.True(resp.Data[0].Permissions[0].Create);
        Assert.False(resp.Data[1].Created);
        Assert.Null(resp.Data[1].RoleId);
    }

    [Fact]
    public void ApplyResult_Deserializes_CreatedRolesAndSkipped()
    {
        const string json = """
        { "success": true, "message": "1 preset role(s) created, 1 skipped", "data": {
          "created": [ { "_id": "r1", "name": "Accountant", "description": "Books.", "presetKey": "accountant", "isSystem": false, "permissions": [] } ],
          "skipped": [ { "key": "cashier", "reason": "Already added from this preset" } ] } }
        """;

        var resp = JsonSerializer.Deserialize<ApiResponse<ApplyRolePresetsResult>>(json)!;

        var role = Assert.Single(resp.Data!.Created);
        Assert.Equal("accountant", role.PresetKey);
        Assert.True(role.IsPreset);
        Assert.True(role.HasDescription);
        var skipped = Assert.Single(resp.Data.Skipped);
        Assert.Equal("cashier", skipped.Key);
    }

    [Fact]
    public void ErrorEnvelope_KeepsErrorCode_ForUnknownPreset()
    {
        const string json = """{ "success": false, "message": "Unknown role preset: wizard", "errorCode": "VALIDATION_ERROR" }""";
        var resp = JsonSerializer.Deserialize<ApiResponse<ApplyRolePresetsResult>>(json)!;
        Assert.False(resp.Success);
        Assert.Equal("VALIDATION_ERROR", resp.Code);
    }

    [Fact]
    public void ApplyRequest_SerializesKeysOnly() =>
        Assert.Equal("""{"keys":["cashier","auditor"]}""",
            JsonSerializer.Serialize(new ApplyRolePresetsRequest { Keys = { "cashier", "auditor" } }));

    [Fact]
    public void RoleRequest_OmitsNullDescription_ButKeepsEmptyToClear()
    {
        var withNull = JsonSerializer.Serialize(new RoleRequest { Name = "X" });
        Assert.DoesNotContain("description", withNull);

        var cleared = JsonSerializer.Serialize(new RoleRequest { Name = "X", Description = "" });
        Assert.Contains("\"description\":\"\"", cleared);
    }

    [Fact]
    public void Role_WithoutPresetFields_StillDeserializes()
    {
        var role = JsonSerializer.Deserialize<Role>("""{ "_id": "r", "name": "Custom", "permissions": [], "isSystem": false }""")!;
        Assert.False(role.IsPreset);
        Assert.False(role.HasDescription);
    }

    // ── View model ──────────────────────────────────────────────────

    [Fact]
    public async Task ViewModel_SelectAllNotAdded_SkipsAddedPresets_AndApplyPostsOnlySelectedKeys()
    {
        var service = new FakeRoleService();
        var vm = new RolePresetsViewModel(service);
        await vm.LoadAsync();

        vm.SelectAllNotAdded();

        Assert.Equal(2, vm.SelectedCount);
        Assert.True(vm.CanApply);
        Assert.False(vm.Presets.First(p => p.Key == "cashier").IsSelected);

        await vm.ApplyAsync();

        Assert.Equal(new[] { "accountant", "auditor" }, service.AppliedKeys);
        Assert.True(vm.AnyCreated);
        Assert.Contains("Added 2 role(s)", vm.ResultMessage);
    }

    private sealed class FakeRoleService : IRoleService
    {
        public List<string> AppliedKeys { get; } = new();

        public Task<List<Role>> GetAllAsync() => Task.FromResult(new List<Role>());

        public Task<List<RolePresetInfo>> GetPresetsAsync() => Task.FromResult(new List<RolePresetInfo>
        {
            new() { Key = "cashier", Name = "Cashier", Created = true, RoleId = "r0" },
            new() { Key = "accountant", Name = "Accountant" },
            new() { Key = "auditor", Name = "Auditor" },
        });

        public Task<ApiResponse<ApplyRolePresetsResult>> ApplyPresetsAsync(IEnumerable<string> keys)
        {
            AppliedKeys.AddRange(keys);
            var result = new ApplyRolePresetsResult();
            foreach (var k in AppliedKeys) result.Created.Add(new Role { Id = k, Name = k, PresetKey = k });
            return Task.FromResult(new ApiResponse<ApplyRolePresetsResult> { Success = true, Data = result });
        }

        public Task<ApiResponse<Role>> CreateAsync(RoleRequest request) => throw new NotSupportedException();
        public Task<ApiResponse<Role>> UpdateAsync(string id, RoleRequest request) => throw new NotSupportedException();
        public Task<ApiResponse<bool>> DeleteAsync(string id) => throw new NotSupportedException();
    }
}
