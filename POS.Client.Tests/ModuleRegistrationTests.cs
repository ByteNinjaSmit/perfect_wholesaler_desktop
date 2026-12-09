using POS.Client.Constants;
using Xunit;

namespace POS.Client.Tests;

public class ModuleRegistrationTests
{
    [Theory]
    [InlineData(AppModules.AuditLogs, "audit_logs")]
    [InlineData(AppModules.GstReports, "gst_reports")]
    [InlineData(AppModules.WarehouseSales, "warehouse_sales")]
    public void NewModuleKeys_MatchServerEnumValues(string actual, string expected)
        => Assert.Equal(expected, actual);

    [Fact]
    public void ModuleCatalog_ListsEachModuleOnce_IncludingNewOnes()
    {
        var keys = ModuleCatalog.All.Select(m => m.Key).ToList();

        Assert.Equal(keys.Count, keys.Distinct().Count());
        Assert.Contains(AppModules.AuditLogs, keys);
        Assert.Contains(AppModules.GstReports, keys);
        Assert.Single(keys, AppModules.WarehouseSales);
    }
}
