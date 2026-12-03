namespace POS.Client.Helpers;

/// <summary>
/// Single rule for "is this bill still a hold?". Only a held bill (status
/// <c>draft</c>) can be edited or cancelled from the Today's panels; every other
/// status (confirmed, estimate, completed, pending, approved, cancelled) is a saved
/// bill and gets view + print only.
/// </summary>
public static class BillLifecycle
{
    public const string DraftStatus = "draft";

    public static bool IsHold(string? status) =>
        string.Equals(status?.Trim(), DraftStatus, StringComparison.OrdinalIgnoreCase);
}
