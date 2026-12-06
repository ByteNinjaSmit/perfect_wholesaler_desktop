namespace POS.Client.Constants;

/// <summary>Reports ▸ Credit — Sale / Return: endpoint, grid tabs and status values.</summary>
public static class CreditReportConstants
{
    public const string Endpoint = "reports/credit-sales";
    public const string Title = "Credit — Sale / Return";

    // Tabs: the first three are the credit-sales list filtered by status (server "status"), the
    // last lists sale-return exchange dues (re-uses the Sale Return Report endpoint).
    public const string TabDue = "due";
    public const string TabSettled = "settled";
    public const string TabAll = "all";
    public const string TabReturnDues = "return_dues";

    public const string StatusDue = "due";
    public const string StatusPartial = "partial";
    public const string StatusSettled = "settled";

    public const string ReceiveTitle = "Receive Credit Payment";
    public const string ReceiveNothingOpen = "This bill has no due left — it is already settled.";
}
