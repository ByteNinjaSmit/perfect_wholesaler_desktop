using POS.Client.Helpers;
using POS.Client.Models;
using Xunit;

namespace POS.Client.Tests.Gst;

/// <summary>NF-D2: the GST endpoints take the FY label (2026-27), never the FY ObjectId.</summary>
public class GstFinancialYearParamTests
{
    [Theory]
    [InlineData("FY 2026-27", "2026-27")]
    [InlineData("2025-26", "2025-26")]
    [InlineData("  FY 2024-25 ", "2024-25")]
    public void ToApiValue_ExtractsLabelFromName(string name, string expected)
    {
        var fy = new FinancialYear { Id = "6650a1b2c3d4e5f607182930", Name = name };
        Assert.Equal(expected, GstFinancialYearParam.ToApiValue(fy));
    }

    [Fact]
    public void ToApiValue_FallsBackToDates_WhenNameHasNoLabel()
    {
        var fy = new FinancialYear { Id = "x", Name = "Current", StartDate = new DateTime(2026, 4, 1), EndDate = new DateTime(2027, 3, 31) };
        Assert.Equal("2026-27", GstFinancialYearParam.ToApiValue(fy));
    }

    [Fact]
    public void ToApiValue_NullWhenNothingToDerive()
    {
        Assert.Null(GstFinancialYearParam.ToApiValue(null));
        Assert.Null(GstFinancialYearParam.ToApiValue(new FinancialYear { Name = "Current" }));
    }

    [Fact]
    public void PeriodsUrl_CarriesLabelNotObjectId()
    {
        var fy = new FinancialYear { Id = "6650a1b2c3d4e5f607182930", Name = "FY 2026-27" };
        var url = HttpQuery.Build("reports/gst/periods", new Dictionary<string, object?> { ["fy"] = GstFinancialYearParam.ToApiValue(fy) });
        Assert.Contains("fy=2026-27", url);
        Assert.DoesNotContain("6650a1b2", url);
    }
}
