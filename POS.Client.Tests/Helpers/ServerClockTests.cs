using POS.Client.Helpers;
using Xunit;

namespace POS.Client.Tests.Helpers;

public class ServerClockTests
{
    [Fact]
    public void Offset_IsHowFarTheServerIsAheadOfThePc()
    {
        // A PC whose clock is a day behind the server must read the server's day.
        var pc = new DateTime(2026, 12, 6, 20, 0, 0, DateTimeKind.Utc);
        var server = new DateTimeOffset(2026, 12, 7, 20, 0, 0, TimeSpan.Zero);

        var offset = ServerClock.OffsetFor(server, pc);

        Assert.Equal(TimeSpan.FromDays(1), offset);
        Assert.Equal(new DateTime(2026, 12, 8), IstDateTime.ToIst(pc + offset).Date); // 20:00Z + 1 day = 01:30 IST on the 8th
    }

    [Fact]
    public void Offset_IsNegativeWhenThePcIsAhead()
    {
        var pc = new DateTime(2026, 12, 6, 10, 0, 0, DateTimeKind.Utc);
        var server = new DateTimeOffset(2026, 12, 6, 9, 30, 0, TimeSpan.Zero);

        Assert.Equal(TimeSpan.FromMinutes(-30), ServerClock.OffsetFor(server, pc));
    }
}
