using POS.Client.Helpers;
using Xunit;

namespace POS.Client.Tests.Helpers;

/// <summary>Last Week preset, month/leap boundaries of the shared presets, and the From/To validation used by the Day Book.</summary>
public class DateRangeRulesTests
{
    private static readonly DateTime Dec9 = new(2026, 12, 9); // a Wednesday

    private static DateRange R(DateRangePreset p, DateTime today) => DateRangePresets.Resolve(p, today)!.Value;

    private static void AssertRange(DateRange r, DateTime from, DateTime to)
    {
        Assert.Equal(from, r.From);
        Assert.Equal(to, r.To);
    }

    // ── Last Week = previous Monday..Sunday ──────────────────────────────────
    [Fact]
    public void LastWeek_Midweek_IsPreviousMondayToSunday()
    {
        Assert.Equal(DayOfWeek.Wednesday, Dec9.DayOfWeek);
        AssertRange(R(DateRangePreset.LastWeek, Dec9), new DateTime(2026, 11, 30), new DateTime(2026, 12, 6));
    }

    [Fact]
    public void LastWeek_OnMonday_IsTheWeekJustEnded()
    {
        var monday = new DateTime(2026, 12, 7);
        Assert.Equal(DayOfWeek.Monday, monday.DayOfWeek);
        AssertRange(R(DateRangePreset.LastWeek, monday), new DateTime(2026, 11, 30), new DateTime(2026, 12, 6));
    }

    [Fact]
    public void LastWeek_OnSunday_IsStillThePreviousWeek()
    {
        var sunday = new DateTime(2026, 12, 13);
        Assert.Equal(DayOfWeek.Sunday, sunday.DayOfWeek);
        AssertRange(R(DateRangePreset.LastWeek, sunday), new DateTime(2026, 11, 30), new DateTime(2026, 12, 6));
    }

    [Fact]
    public void LastWeek_CrossesYearAndLeapDayBoundaries()
    {
        // Thu 2027-01-07 -> Mon 2026-12-28 .. Sun 2027-01-03
        AssertRange(R(DateRangePreset.LastWeek, new DateTime(2027, 1, 7)), new DateTime(2026, 12, 28), new DateTime(2027, 1, 3));
        // Tue 2028-03-07 -> Mon 2028-02-28 .. Sun 2028-03-05 (leap year, spans 29 Feb)
        var r = R(DateRangePreset.LastWeek, new DateTime(2028, 3, 7));
        AssertRange(r, new DateTime(2028, 2, 28), new DateTime(2028, 3, 5));
        Assert.Equal(7, (r.To - r.From).Days + 1);
    }

    [Fact]
    public void LastWeek_IsAlwaysSevenDaysMondayToSunday()
    {
        for (var d = new DateTime(2026, 1, 1); d < new DateTime(2028, 12, 31); d = d.AddDays(1))
        {
            var r = R(DateRangePreset.LastWeek, d);
            Assert.Equal(DayOfWeek.Monday, r.From.DayOfWeek);
            Assert.Equal(DayOfWeek.Sunday, r.To.DayOfWeek);
            Assert.Equal(6, (r.To - r.From).Days);
            Assert.True(r.To < d.Date);
        }
    }

    [Fact]
    public void LastWeek_IsOfferedBetweenLast7DaysAndThisMonth_AndReportChipsKeepIt()
    {
        var labels = DateRangePresets.Options.Select(o => o.Preset).ToList();
        Assert.Equal(labels.IndexOf(DateRangePreset.Last7Days) + 1, labels.IndexOf(DateRangePreset.LastWeek));
        Assert.Contains(ReportDatePresets.Options, o => o.Preset == DateRangePreset.LastWeek);
    }

    // ── Month / leap-day boundaries of the shared presets ────────────────────
    [Fact]
    public void Last6Months_From31Aug_StartsOnFirstOfMarch()
    {
        AssertRange(R(DateRangePreset.Last6Months, new DateTime(2026, 8, 31)), new DateTime(2026, 3, 1), new DateTime(2026, 8, 31));
    }

    [Fact]
    public void LastMonth_FromMarch31_IsAllOfFebruary_IncludingLeapDay()
    {
        AssertRange(R(DateRangePreset.LastMonth, new DateTime(2027, 3, 31)), new DateTime(2027, 2, 1), new DateTime(2027, 2, 28));
        AssertRange(R(DateRangePreset.LastMonth, new DateTime(2028, 3, 31)), new DateTime(2028, 2, 1), new DateTime(2028, 2, 29));
    }

    [Fact]
    public void LastMonth_FromJanuary_IsDecemberOfPreviousYear()
    {
        AssertRange(R(DateRangePreset.LastMonth, new DateTime(2027, 1, 15)), new DateTime(2026, 12, 1), new DateTime(2026, 12, 31));
    }

    [Fact]
    public void LastYear_OnLeapDay_IsThePreviousCalendarYear()
    {
        AssertRange(R(DateRangePreset.LastYear, new DateTime(2028, 2, 29)), new DateTime(2027, 1, 1), new DateTime(2027, 12, 31));
    }

    [Fact]
    public void EveryDayBookPresetFitsTheRangeCap_AndNeverEndsInTheFuture()
    {
        foreach (var option in ReportDatePresets.Options)
        {
            foreach (var today in new[] { Dec9, new DateTime(2028, 2, 29), new DateTime(2026, 8, 31), new DateTime(2026, 1, 1) })
            {
                var check = DateRangeRules.Validate(R(option.Preset, today).From, R(option.Preset, today).To, today);
                Assert.True(check.IsValid, $"{option.Label} on {today:yyyy-MM-dd}: {check.Error}");
                Assert.False(check.WasClamped, $"{option.Label} on {today:yyyy-MM-dd}");
            }
        }
    }

    // ── Validate ─────────────────────────────────────────────────────────────
    [Fact]
    public void Validate_ValidRange_HasNoError()
    {
        var c = DateRangeRules.Validate(new DateTime(2026, 11, 1), new DateTime(2026, 11, 30), Dec9);
        Assert.True(c.IsValid);
        Assert.False(c.WasClamped);
        AssertRange(c.Range, new DateTime(2026, 11, 1), new DateTime(2026, 11, 30));
    }

    [Fact]
    public void Validate_ToInTheFuture_IsClampedToToday()
    {
        var c = DateRangeRules.Validate(new DateTime(2026, 12, 1), new DateTime(2026, 12, 25), Dec9);
        Assert.True(c.IsValid);
        Assert.True(c.WasClamped);
        AssertRange(c.Range, new DateTime(2026, 12, 1), Dec9);
    }

    [Fact]
    public void Validate_FromAfterTo_IsAnError()
    {
        var c = DateRangeRules.Validate(new DateTime(2026, 12, 5), new DateTime(2026, 12, 4), Dec9);
        Assert.False(c.IsValid);
        Assert.Equal(DateRangeRules.FromAfterToMessage, c.Error);
    }

    [Fact]
    public void Validate_FromInTheFuture_IsAnError()
    {
        var c = DateRangeRules.Validate(new DateTime(2026, 12, 20), new DateTime(2026, 12, 25), Dec9);
        Assert.Equal(DateRangeRules.FutureFromMessage, c.Error);
    }

    [Fact]
    public void Validate_Allows366Days_RejectsMore()
    {
        var today = new DateTime(2028, 12, 31);
        // 2028-01-01 .. 2028-12-31 is 366 days (leap year).
        Assert.True(DateRangeRules.Validate(new DateTime(2028, 1, 1), today, today).IsValid);
        var tooLong = DateRangeRules.Validate(new DateTime(2027, 12, 31), today, today);
        Assert.False(tooLong.IsValid);
        Assert.Equal(DateRangeRules.TooLongMessage(367, DateRangeRules.MaxRangeDays), tooLong.Error);
        Assert.Contains("366", tooLong.Error);
    }

    [Fact]
    public void Validate_IgnoresTimeOfDay()
    {
        var c = DateRangeRules.Validate(Dec9.AddHours(23), Dec9.AddHours(1), Dec9.AddHours(12));
        Assert.True(c.IsValid);
        AssertRange(c.Range, Dec9, Dec9);
    }

    // ── Period label (export / WhatsApp) ─────────────────────────────────────
    [Fact]
    public void FormatPeriod_SingleDayVsRange()
    {
        static string F(DateTime d) => d.ToString("dd-MM-yyyy");
        Assert.Equal("09-12-2026", DateRangeRules.FormatPeriod(Dec9, Dec9.AddHours(5), F));
        Assert.Equal("01-11-2026 – 30-11-2026",
            DateRangeRules.FormatPeriod(new DateTime(2026, 11, 1), new DateTime(2026, 11, 30), F));
    }
}
