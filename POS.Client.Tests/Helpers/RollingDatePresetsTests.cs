using POS.Client.Helpers;
using Xunit;

namespace POS.Client.Tests.Helpers;

/// <summary>Day Book's rolling Last 6 Months / Last Year presets; the shared calendar-based presets must not change.</summary>
public class RollingDatePresetsTests
{
    private static DateRange Roll(DateRangePreset p, DateTime today) => ReportDatePresets.ResolveRolling(p, today)!.Value;

    private static void AssertRange(DateRange r, DateTime from, DateTime to)
    {
        Assert.Equal(from, r.From);
        Assert.Equal(to, r.To);
    }

    [Fact]
    public void Last6Months_Rolls_FromToday()
    {
        AssertRange(Roll(DateRangePreset.Last6Months, new DateTime(2026, 12, 9)), new DateTime(2026, 6, 10), new DateTime(2026, 12, 9));
    }

    [Fact]
    public void Last6Months_MonthEndCases_AreClamped()
    {
        // 31 Aug - 6 months clamps to 28 Feb (non-leap) -> +1 day = 1 Mar.
        AssertRange(Roll(DateRangePreset.Last6Months, new DateTime(2026, 8, 31)), new DateTime(2026, 3, 1), new DateTime(2026, 8, 31));
        // 31 Mar - 6 months = 30 Sep -> 1 Oct.
        AssertRange(Roll(DateRangePreset.Last6Months, new DateTime(2026, 3, 31)), new DateTime(2025, 10, 1), new DateTime(2026, 3, 31));
        // 29 Feb 2028 - 6 months = 29 Aug 2027 -> 30 Aug.
        AssertRange(Roll(DateRangePreset.Last6Months, new DateTime(2028, 2, 29)), new DateTime(2027, 8, 30), new DateTime(2028, 2, 29));
        // 28 Feb 2027 (non-leap) - 6 months = 28 Aug 2026 -> 29 Aug.
        AssertRange(Roll(DateRangePreset.Last6Months, new DateTime(2027, 2, 28)), new DateTime(2026, 8, 29), new DateTime(2027, 2, 28));
    }

    [Fact]
    public void LastYear_Rolls_AcrossTheYearBoundary()
    {
        AssertRange(Roll(DateRangePreset.LastYear, new DateTime(2026, 12, 9)), new DateTime(2025, 12, 10), new DateTime(2026, 12, 9));
        AssertRange(Roll(DateRangePreset.LastYear, new DateTime(2026, 1, 1)), new DateTime(2025, 1, 2), new DateTime(2026, 1, 1));
        AssertRange(Roll(DateRangePreset.LastYear, new DateTime(2026, 12, 31)), new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
    }

    [Fact]
    public void LastYear_LeapDayCases()
    {
        // 29 Feb 2028 - 12 months clamps to 28 Feb 2027 -> from 1 Mar 2027 (366 days incl. the leap day).
        var leapEnd = Roll(DateRangePreset.LastYear, new DateTime(2028, 2, 29));
        AssertRange(leapEnd, new DateTime(2027, 3, 1), new DateTime(2028, 2, 29));
        Assert.Equal(366, (leapEnd.To - leapEnd.From).Days + 1);

        // 1 Mar 2028: the window contains 29 Feb 2028 and is the longest case.
        var afterLeap = Roll(DateRangePreset.LastYear, new DateTime(2028, 3, 1));
        AssertRange(afterLeap, new DateTime(2027, 3, 2), new DateTime(2028, 3, 1));
        Assert.Equal(366, (afterLeap.To - afterLeap.From).Days + 1);

        // 28 Feb 2027 (non-leap, window has no leap day): 365 days.
        var plain = Roll(DateRangePreset.LastYear, new DateTime(2027, 2, 28));
        AssertRange(plain, new DateTime(2026, 3, 1), new DateTime(2027, 2, 28));
        Assert.Equal(365, (plain.To - plain.From).Days + 1);
    }

    [Fact]
    public void RollingPresets_AlwaysPassTheDayCap_EveryDayAcrossLeapYears()
    {
        for (var d = new DateTime(2023, 1, 1); d <= new DateTime(2029, 12, 31); d = d.AddDays(1))
        {
            foreach (var preset in new[] { DateRangePreset.Last6Months, DateRangePreset.LastYear })
            {
                var r = Roll(preset, d);
                Assert.Equal(d, r.To);
                var check = DateRangeRules.Validate(r.From, r.To, d);
                Assert.True(check.IsValid, $"{preset} on {d:yyyy-MM-dd}: {check.Error}");
                Assert.False(check.WasClamped);
                Assert.True((r.To - r.From).Days + 1 <= DateRangeRules.MaxRangeDays);
            }
        }
    }

    [Fact]
    public void OtherPresets_ResolveExactlyAsTheSharedOnes()
    {
        var today = new DateTime(2026, 12, 9);
        foreach (var preset in Enum.GetValues<DateRangePreset>())
        {
            if (preset is DateRangePreset.Last6Months or DateRangePreset.LastYear) continue;
            Assert.Equal(DateRangePresets.Resolve(preset, today), ReportDatePresets.ResolveRolling(preset, today));
        }
    }

    [Fact]
    public void SharedPresets_StayCalendarBased()
    {
        var today = new DateTime(2026, 12, 9);
        AssertRange(DateRangePresets.Resolve(DateRangePreset.Last6Months, today)!.Value, new DateTime(2026, 7, 1), today);
        AssertRange(DateRangePresets.Resolve(DateRangePreset.LastYear, today)!.Value, new DateTime(2025, 1, 1), new DateTime(2025, 12, 31));
        AssertRange(ReportDatePresets.Resolve(DateRangePreset.LastYear, today)!.Value, new DateTime(2025, 1, 1), new DateTime(2025, 12, 31));
    }
}
