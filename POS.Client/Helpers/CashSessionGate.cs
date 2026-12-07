using System;
using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>
/// Daily cash-session gate for transaction screens (Sale Invoice, Sale Return, …).
///
/// A store may only transact when it has a cash session that was opened
/// <b>today</b> (IST). If yesterday's session is still open it must be closed and
/// a fresh one opened first — otherwise the day's cash movements pile onto the
/// stale session and the tally is meaningless.
///
/// Pure helper (no UI, no I/O) so it is reusable and testable. The caller fetches
/// the active session (store-scoped) and passes it in.
/// </summary>
public static class CashSessionGate
{
    public enum GateStatus
    {
        /// <summary>A session opened today is open — billing allowed.</summary>
        Allowed,
        /// <summary>No open session for this store — one must be opened.</summary>
        NoSession,
        /// <summary>An open session from an earlier day — it must be closed first.</summary>
        StaleSession,
    }

    public sealed class Result
    {
        public GateStatus Status { get; init; }
        public string Message { get; init; } = string.Empty;
        public bool Allowed => Status == GateStatus.Allowed;
    }

    /// <summary>
    /// Evaluate whether <paramref name="active"/> (the store's open session, or
    /// null) permits starting a Sale Invoice right now.
    /// </summary>
    /// <param name="active">Store-scoped open session from the API, or null.</param>
    /// <param name="storeLabel">Store name for the user-facing message.</param>
    /// <param name="documentLabel">Screen name for the user-facing message (e.g. "Sale Invoice", "Sale Return").</param>
    public static Result Evaluate(CashSession? active, string storeLabel, string documentLabel = "Sale Invoice")
    {
        var store = string.IsNullOrWhiteSpace(storeLabel) ? "this store" : storeLabel.Trim();
        var doc = string.IsNullOrWhiteSpace(documentLabel) ? "a transaction" : documentLabel.Trim();

        if (active == null || !active.IsOpen)
        {
            return new Result
            {
                Status = GateStatus.NoSession,
                Message =
                    $"No cash session is open for {store}. Open today's session from " +
                    $"Cash Management ▸ Cash Tally before creating a {doc}.",
            };
        }

        // openedAt is authoritative; fall back to sessionDate for legacy rows.
        var openedUtc = (active.OpenedAt ?? active.SessionDate)?.ToUniversalTime();
        if (openedUtc == null)
            return new Result { Status = GateStatus.Allowed };

        var tz = CashSessionPolicy.IndiaTimeZone();
        var openedIst = TimeZoneInfo.ConvertTimeFromUtc(openedUtc.Value, tz);
        var nowIst = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);

        if (openedIst.Date < nowIst.Date)
        {
            return new Result
            {
                Status = GateStatus.StaleSession,
                Message =
                    $"The cash session for {store} was opened on {openedIst:dd-MMM-yyyy} and is still open. " +
                    "Close it and open a fresh session for today (Cash Management ▸ Cash Tally) " +
                    $"before creating a {doc}. " +
                    "It can be closed only when the counted cash tallies (Cash Management ▸ Cash Tally).",
            };
        }

        return new Result { Status = GateStatus.Allowed };
    }
}
