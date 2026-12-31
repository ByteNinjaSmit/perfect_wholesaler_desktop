namespace POS.Client.Constants;

/// <summary>Attendance tab of the Staff screen: endpoints and timing.</summary>
public static class StaffAttendanceConstants
{
    public const string DayEndpoint = "staff/attendance/day";
    public const string BulkEndpoint = "staff/attendance/bulk";
    public const string CheckOutAllEndpoint = "staff/attendance/check-out-all";
    public const string RegisterEndpoint = "staff/attendance/register";

    /// <summary>Today's board reloads by itself this often while it is on screen.</summary>
    public static readonly TimeSpan AutoRefreshInterval = TimeSpan.FromSeconds(60);

    /// <summary>Names listed in the "could not be marked" message.</summary>
    public const int ListedFailures = 12;

    public const string CorrectTitle = "Correct Attendance";
}
