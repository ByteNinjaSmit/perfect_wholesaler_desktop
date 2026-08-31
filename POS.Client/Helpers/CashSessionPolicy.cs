using System;
using POS.Client.Constants;

namespace POS.Client.Helpers;

/// <summary>
/// Central rule for when a cash session may be manually closed.
///
///   Super admin (no store scope)  → no time restriction, close anytime.
///   Store-scoped user (e.g. store manager) → a session opened *today* (IST)
///       may only be closed after the cutoff hour (7:00 PM IST). A session
///       opened on an earlier day may be closed anytime.
///
/// Mirrors the server guard in cash-session.service.ts so the desktop UI can
/// pre-empt the rejection instead of surfacing a raw API error. Kept as a
/// pure helper (no UI, no state) so it is reusable and testable.
/// </summary>
public static class CashSessionPolicy
{
    /// <summary>
    /// IST time zone, with a fixed UTC+05:30 fallback for non-Windows / stripped
    /// tz databases. Shared by every cash-session time rule (close gate, daily
    /// session gate) so the fallback lives in one place.
    /// </summary>
    public static TimeZoneInfo IndiaTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(CashEnums.IndiaTimeZoneId);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            // Non-Windows / stripped tz db fallback: IST is a fixed UTC+05:30 offset.
            return TimeZoneInfo.CreateCustomTimeZone("IST", TimeSpan.FromMinutes(330), "IST", "IST");
        }
    }

    /// <summary>
    /// True when the active session identified by <paramref name="openedAt"/>
    /// may be closed at the current moment for the given user scope.
    /// </summary>
    /// <param name="openedAt">Session open timestamp (server UTC). Null → not blocked.</param>
    /// <param name="isSuperAdmin">True for a user with no store scope.</param>
    public static bool CanCloseNow(DateTime? openedAt, bool isSuperAdmin)
    {
        if (isSuperAdmin) return true;      // super admin: unrestricted
        if (openedAt == null) return true;  // no data → do not block

        var tz = IndiaTimeZone();
        // ToUniversalTime() normalises Kind (Utc → no-op, Local → converted) so
        // ConvertTimeFromUtc never throws on a Local-kind input.
        var openedIst = TimeZoneInfo.ConvertTimeFromUtc(openedAt.Value.ToUniversalTime(), tz);
        var nowIst = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);

        // Opened on an earlier IST day → closable anytime.
        if (openedIst.Date != nowIst.Date) return true;

        // Opened today → only after the cutoff hour.
        return nowIst.Hour >= CashEnums.SessionCloseCutoffHourIst;
    }
}
