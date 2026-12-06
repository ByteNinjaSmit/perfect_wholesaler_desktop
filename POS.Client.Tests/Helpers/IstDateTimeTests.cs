using POS.Client.Helpers;
using Xunit;

namespace POS.Client.Tests.Helpers;

public class IstDateTimeTests
{
    [Fact]
    public void Utc_IsShownInIst_TwelveHour()
    {
        var utc = new DateTime(2026, 12, 6, 10, 29, 0, DateTimeKind.Utc);
        Assert.Equal("06/12/2026 03:59 PM", IstDateTime.Format(utc));
        Assert.Equal("03:59 PM", IstDateTime.Format(utc, IstDateTime.Time12h));
    }

    [Fact]
    public void Morning_UsesAm_AndPadsHour()
    {
        var utc = new DateTime(2026, 12, 6, 3, 0, 0, DateTimeKind.Utc);
        Assert.Equal("06/12/26 08:30 AM", IstDateTime.Format(utc, IstDateTime.ShortDateTime12h));
    }

    [Fact]
    public void Local_IsConvertedFromThePcZone()
    {
        var local = new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Local);
        var expected = IstDateTime.ToIst(local.ToUniversalTime());
        Assert.Equal(expected, IstDateTime.ToIst(local));
    }
}
