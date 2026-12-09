using POS.Client.Helpers;
using Xunit;

namespace POS.Client.Tests.Expenses;

public class DateRangePresetsTests
{
    private static readonly DateTime Dec9 = new(2026, 12, 9);

    private static DateRange R(DateRangePreset p, DateTime today) => DateRangePresets.Resolve(p, today)!.Value;

    private static void AssertRange(DateRange r, DateTime from, DateTime to)
    {
        Assert.Equal(from, r.From);
        Assert.Equal(to, r.To);
    }

    [Fact]
    public void Today_IsASingleDay() => AssertRange(R(DateRangePreset.Today, Dec9), Dec9, Dec9);

    [Fact]
    public void Today_IgnoresTimeOfDay() =>
        AssertRange(R(DateRangePreset.Today, Dec9.AddHours(17).AddMinutes(30)), Dec9, Dec9);

    [Fact]
    public void Yesterday_IsThePreviousDay() =>
        AssertRange(R(DateRangePreset.Yesterday, Dec9), new DateTime(2026, 12, 8), new DateTime(2026, 12, 8));

    [Fact]
    public void Yesterday_CrossesMonthAndYearBoundary()
    {
        AssertRange(R(DateRangePreset.Yesterday, new DateTime(2026, 3, 1)), new DateTime(2026, 2, 28), new DateTime(2026, 2, 28));
        AssertRange(R(DateRangePreset.Yesterday, new DateTime(2027, 1, 1)), new DateTime(2026, 12, 31), new DateTime(2026, 12, 31));
    }

    [Fact]
    public void Last7Days_IsTodayMinusSixThroughToday() =>
        AssertRange(R(DateRangePreset.Last7Days, Dec9), new DateTime(2026, 12, 3), Dec9);

    [Fact]
    public void Last7Days_CrossesYearBoundary() =>
        AssertRange(R(DateRangePreset.Last7Days, new DateTime(2027, 1, 3)), new DateTime(2026, 12, 28), new DateTime(2027, 1, 3));

    [Fact]
    public void ThisMonth_IsFirstThroughToday() =>
        AssertRange(R(DateRangePreset.ThisMonth, Dec9), new DateTime(2026, 12, 1), Dec9);

    [Fact]
    public void ThisMonth_OnFirstDay_IsThatSingleDay() =>
        AssertRange(R(DateRangePreset.ThisMonth, new DateTime(2026, 3, 1)), new DateTime(2026, 3, 1), new DateTime(2026, 3, 1));

    [Fact]
    public void LastMonth_IsTheWholePreviousMonth() =>
        AssertRange(R(DateRangePreset.LastMonth, Dec9), new DateTime(2026, 11, 1), new DateTime(2026, 11, 30));

    [Fact]
    public void LastMonth_FromMarch31_IsFebruaryNotMarch() =>
        AssertRange(R(DateRangePreset.LastMonth, new DateTime(2026, 3, 31)), new DateTime(2026, 2, 1), new DateTime(2026, 2, 28));

    [Fact]
    public void LastMonth_HandlesLeapFebruary() =>
        AssertRange(R(DateRangePreset.LastMonth, new DateTime(2028, 3, 15)), new DateTime(2028, 2, 1), new DateTime(2028, 2, 29));

    [Fact]
    public void LastMonth_FromJanuary_IsPreviousDecember() =>
        AssertRange(R(DateRangePreset.LastMonth, new DateTime(2027, 1, 1)), new DateTime(2026, 12, 1), new DateTime(2026, 12, 31));

    [Fact]
    public void Last6Months_IsFirstOfMonthFiveMonthsAgoThroughToday() =>
        AssertRange(R(DateRangePreset.Last6Months, Dec9), new DateTime(2026, 7, 1), Dec9);

    [Fact]
    public void Last6Months_CrossesYearBoundary() =>
        AssertRange(R(DateRangePreset.Last6Months, new DateTime(2027, 1, 1)), new DateTime(2026, 8, 1), new DateTime(2027, 1, 1));

    [Fact]
    public void Last6Months_FromMarch31() =>
        AssertRange(R(DateRangePreset.Last6Months, new DateTime(2026, 3, 31)), new DateTime(2025, 10, 1), new DateTime(2026, 3, 31));

    [Fact]
    public void LastYear_IsThePreviousCalendarYear()
    {
        AssertRange(R(DateRangePreset.LastYear, Dec9), new DateTime(2025, 1, 1), new DateTime(2025, 12, 31));
        AssertRange(R(DateRangePreset.LastYear, new DateTime(2027, 1, 1)), new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
        AssertRange(R(DateRangePreset.LastYear, new DateTime(2026, 12, 31)), new DateTime(2025, 1, 1), new DateTime(2025, 12, 31));
    }

    [Theory]
    [InlineData(DateRangePreset.AllTime)]
    [InlineData(DateRangePreset.Custom)]
    public void AllTimeAndCustom_HaveNoPresetRange(DateRangePreset preset) =>
        Assert.Null(DateRangePresets.Resolve(preset, Dec9));

    [Fact]
    public void EveryPresetResolvesToAValidRange()
    {
        foreach (var option in DateRangePresets.Options)
        {
            var r = DateRangePresets.Resolve(option.Preset, Dec9);
            if (r is { } range) Assert.True(range.IsValid, option.Label);
        }
    }

    [Fact]
    public void ForMonth_PastMonthIsFull_RunningMonthIsCappedAtToday()
    {
        AssertRange(DateRangePresets.ForMonth(new DateTime(2026, 10, 17), Dec9), new DateTime(2026, 10, 1), new DateTime(2026, 10, 31));
        AssertRange(DateRangePresets.ForMonth(Dec9, Dec9), new DateTime(2026, 12, 1), Dec9);
    }

    [Fact]
    public void PresetForMonth_MapsCurrentAndPreviousMonthOnly()
    {
        Assert.Equal(DateRangePreset.ThisMonth, DateRangePresets.PresetForMonth(new DateTime(2026, 12, 1), Dec9));
        Assert.Equal(DateRangePreset.LastMonth, DateRangePresets.PresetForMonth(new DateTime(2026, 11, 1), Dec9));
        Assert.Null(DateRangePresets.PresetForMonth(new DateTime(2026, 10, 1), Dec9));
    }

    [Fact]
    public void Format_WholeOrRunningMonth_ShowsMonthName()
    {
        Assert.Equal("December 2026", DateRangePresets.Format(R(DateRangePreset.ThisMonth, Dec9), Dec9));
        Assert.Equal("November 2026", DateRangePresets.Format(R(DateRangePreset.LastMonth, Dec9), Dec9));
    }

    [Fact]
    public void Format_OtherRanges_ShowBothDates()
    {
        Assert.Equal("09 Dec 2026 – 09 Dec 2026", DateRangePresets.Format(R(DateRangePreset.Today, Dec9), Dec9));
        Assert.Equal("03 Dec 2026 – 09 Dec 2026", DateRangePresets.Format(R(DateRangePreset.Last7Days, Dec9), Dec9));
        Assert.Equal("01 Jan 2025 – 31 Dec 2025", DateRangePresets.Format(R(DateRangePreset.LastYear, Dec9), Dec9));
    }

    [Fact]
    public void Format_NoRange_IsAllTime() => Assert.Equal("All time", DateRangePresets.Format(null, Dec9));

    [Fact]
    public void DateRange_IsValid_AndApiParams()
    {
        Assert.False(new DateRange(Dec9, Dec9.AddDays(-1)).IsValid);
        Assert.True(new DateRange(Dec9, Dec9).IsValid);
        var r = new DateRange(new DateTime(2026, 3, 1), new DateTime(2026, 3, 31));
        Assert.Equal("2026-03-01", r.FromParam);
        Assert.Equal("2026-03-31", r.ToParam);
    }
}
