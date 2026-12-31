namespace POS.Client.Constants;

/// <summary>Reports ▸ Customer Contacts: endpoint, titles and user-facing messages.</summary>
public static class CustomerContactsConstants
{
    public const string Endpoint = "reports/customer-contacts";

    public const string Title = "Customer Contacts";

    public const string SegmentAll = "all";
    public const string SegmentDue = "due";
    public const string SegmentRepeat = "repeat";
    public const string SegmentInactive = "inactive";

    public const string SortRecent = "recent";
    public const string SortName = "name";
    public const string SortAmount = "amount";
    public const string SortBills = "bills";

    public static string CopiedOne(string mobile) => $"Copied {mobile}.";

    public static string WalkInText(int bills) => bills switch
    {
        <= 0 => string.Empty,
        1 => "1 bill was made without a mobile number (walk-in).",
        _ => $"{bills:N0} bills were made without a mobile number (walk-in).",
    };

    public const string CopyingStatus = "Copying contact numbers…";
    public const string NothingToCopy = "No contact numbers to copy.";
    public const string CopyFailed = "Could not copy to the clipboard. Close any app that is locking it and retry.";

    /// <summary>Status line after a successful "Copy all".</summary>
    public static string CopiedStatus(int count, int total) => count < total
        ? $"Copied the first {count:N0} of {total:N0} numbers."
        : $"Copied {count:N0} number(s) to the clipboard.";

    /// <summary>One mobile per line, ready to paste into a sheet or a bulk-message tool.</summary>
    public static string JoinMobiles(IEnumerable<string> mobiles) =>
        string.Join(Environment.NewLine, mobiles.Where(m => !string.IsNullOrWhiteSpace(m)).Select(m => m.Trim()));

    /// <summary>Longest search the server takes.</summary>
    public const int SearchMaxLength = 60;
}
