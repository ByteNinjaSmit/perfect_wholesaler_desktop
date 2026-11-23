using System.Text.Json;
using POS.Client.Models;
using POS.Client.Services.Export;
using Xunit;

namespace POS.Client.Tests.Audit;

public class AuditLogTests
{
    [Fact]
    public void AuditChange_IsModified_DetectsDifferences()
    {
        var modified = new AuditChange
        {
            Field = "retailRate",
            Before = 120,
            After = 135
        };

        Assert.True(modified.IsModified);
        Assert.Equal("120", modified.BeforeDisplay);
        Assert.Equal("135", modified.AfterDisplay);
        Assert.False(modified.IsRedacted);
    }

    [Fact]
    public void AuditChange_IsRedacted_IdentifiesRedaction()
    {
        var redacted = new AuditChange
        {
            Field = "passwordHash",
            Before = "***",
            After = "***"
        };

        Assert.False(redacted.IsModified);
        Assert.True(redacted.IsRedacted);
    }

    [Fact]
    public void AuditLogListItem_DisplayHelpers_FormatCorrectly()
    {
        var item = new AuditLogListItem
        {
            Id = "672f0001",
            OccurredAt = new DateTime(2026, 11, 21, 14, 30, 0, DateTimeKind.Local),
            Actor = new AuditActor { Name = "Alice", RoleName = "Manager" },
            Action = "SALE_CONFIRMED",
            Category = "sales",
            Entity = new AuditEntity { Type = "sale", RefNo = "SAL/26-27/0001" },
            Amount = 1500.50m,
            Summary = "Sale confirmed for 1500.50"
        };

        Assert.Equal("Alice", item.UserName);
        Assert.Equal("Manager", item.UserRole);
        Assert.Equal("sale", item.EntityType);
        Assert.Equal("SAL/26-27/0001", item.RefNo);
        Assert.Equal("₹ 1,500.50", item.AmountDisplay);
        Assert.Contains("21-11-2026", item.TimeDisplay);
    }

    [Fact]
    public void AuditLog_ExportColumns_BuildProperly()
    {
        var columns = ExportColumnBuilder.For<AuditLogListItem>()
            .Text("Time", r => r.TimeDisplay)
            .Text("User", r => r.UserName)
            .Text("Role", r => r.UserRole)
            .Text("Action", r => r.Action)
            .Currency("Amount", r => r.Amount, ExportTotal.Sum)
            .Build();

        Assert.Equal(5, columns.Count);
        Assert.Equal("Time", columns[0].Header);
        Assert.Equal(ExportCellKind.Currency, columns[4].Kind);
        Assert.Equal(ExportTotal.Sum, columns[4].Total);
    }
}

public class AuditQuickFilterTests
{
    [Fact]
    public void Chips_MapToServerCategories()
    {
        var map = POS.Client.Helpers.AuditQuickFilters.All.ToDictionary(c => c.Label, c => c.CategoryCsv);
        Assert.Equal("price", map["Price edits"]);
        Assert.Equal("deletion", map["Deletions/Cancels"]);
        Assert.Equal("discount", map["Discounts"]);
        Assert.Equal("cash", map["Cash adjustments"]);
        Assert.Equal("auth,rbac", map["Logins/Security"]);
    }

    [Fact]
    public void ResolveCategory_ChipWinsOverCombo()
    {
        var chip = POS.Client.Helpers.AuditQuickFilters.All[0];
        Assert.Equal("price", POS.Client.Helpers.AuditQuickFilters.ResolveCategory(chip, "cash"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("All Categories")]
    public void ResolveCategory_NoChipAllMeansNoFilter(string? combo)
        => Assert.Null(POS.Client.Helpers.AuditQuickFilters.ResolveCategory(null, combo));

    [Fact]
    public void ResolveCategory_NoChipUsesCombo()
        => Assert.Equal("cash", POS.Client.Helpers.AuditQuickFilters.ResolveCategory(null, "cash"));
}
