using System.Net.Http;

namespace POS.Client.Helpers;

/// <summary>
/// The server's clock, learnt from the <c>Date</c> header of every API response. The PC clock may be
/// wrong or in another time zone, so anything that decides "what day is it" or shows the bill time
/// uses this instead; the server also stamps every bill itself, so PCs can never disagree on it.
/// Until the first response arrives the PC clock is used.
/// </summary>
public static class ServerClock
{
    private static long _offsetTicks;

    /// <summary>Current UTC instant according to the server.</summary>
    public static DateTime UtcNow => DateTime.UtcNow.AddTicks(Interlocked.Read(ref _offsetTicks));

    /// <summary>Learn the offset from a response's Date header (second precision).</summary>
    public static void Observe(HttpResponseMessage response)
    {
        var date = response.Headers.Date;
        if (date == null) return;
        Interlocked.Exchange(ref _offsetTicks, OffsetFor(date.Value, DateTime.UtcNow).Ticks);
    }

    /// <summary>How far the server is ahead of a PC whose UTC clock reads <paramref name="pcUtcNow"/>.</summary>
    public static TimeSpan OffsetFor(DateTimeOffset serverNow, DateTime pcUtcNow) => serverNow.UtcDateTime - pcUtcNow;
}

/// <summary>Feeds <see cref="ServerClock"/> from every response of the client it is attached to.</summary>
public sealed class ServerClockHandler : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken);
        ServerClock.Observe(response);
        return response;
    }
}
