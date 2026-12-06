using System.Net.Http;
using POS.Client.Helpers;
using Xunit;

namespace POS.Client.Tests.Helpers;

public class ServerClockTests : IDisposable
{
    // The clock is static: put it back in step with this PC so other tests are unaffected.
    public void Dispose()
    {
        using var sync = new HttpResponseMessage();
        sync.Headers.Date = DateTimeOffset.UtcNow;
        ServerClock.Observe(sync);
    }

    [Fact]
    public void Observe_ShiftsTheClockToTheServersDateHeader()
    {
        // A PC whose clock is a day behind the server must still read the server's day.
        var serverNow = DateTimeOffset.UtcNow.AddDays(1);
        using var response = new HttpResponseMessage();
        response.Headers.Date = serverNow;

        ServerClock.Observe(response);

        Assert.True(Math.Abs((ServerClock.UtcNow - serverNow.UtcDateTime).TotalSeconds) < 5);
        Assert.Equal(IstDateTime.ToIst(serverNow.UtcDateTime).Date, IstDateTime.Today);
    }

    [Fact]
    public void Observe_IgnoresResponsesWithoutADate()
    {
        var before = ServerClock.UtcNow;
        using var response = new HttpResponseMessage();
        response.Headers.Date = null;

        ServerClock.Observe(response);

        Assert.True(Math.Abs((ServerClock.UtcNow - before).TotalSeconds) < 5);
    }
}
