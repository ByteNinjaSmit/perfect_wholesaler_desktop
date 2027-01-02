namespace POS.Client.Constants;

/// <summary>Stock transfer status values and their labels. Values MUST match the server.</summary>
public static class TransferStatuses
{
    public const string Created    = "created";
    public const string Dispatched = "dispatched";
    public const string Completed  = "completed";
    public const string Cancelled  = "cancelled";
    public const string Returned   = "returned";

    public static string Label(string? status) => status switch
    {
        Created    => "Created",
        Dispatched => "Dispatched",
        Completed  => "Completed",
        Cancelled  => "Cancelled",
        Returned   => "Returned",
        _          => status ?? string.Empty,
    };
}

/// <summary>"Return to warehouse" of a completed transfer.</summary>
public static class TransferReturnRules
{
    public const string Title = "Return to Warehouse";
    public const int MinReasonLength = 3;
    public const int MaxReasonLength = 200;
}
