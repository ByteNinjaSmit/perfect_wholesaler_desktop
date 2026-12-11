namespace POS.Client.Constants;

/// <summary>Contract values of the bill balance lookup and the wording of its on-screen notice.</summary>
public static class BillBalanceConstants
{
    public const string Route = "ledger/bill-balance";
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    public const string ReasonForbidden = "forbidden";
    public const string ReasonUnreachable = "unreachable";
    public const string ReasonMismatch = "mismatch";

    private const string SaleDocType = "sale";

    /// <summary>The server's document type for a print document; null when that document has no party balance.</summary>
    public static string? DocType(string documentKey) => documentKey switch
    {
        PrintDocKeys.SaleInvoice => SaleDocType,
        PrintDocKeys.WarehouseSale or PrintDocKeys.FranchiseSale or PrintDocKeys.FranchisePurchase
            or PrintDocKeys.Purchase or PrintDocKeys.SaleReturn or PrintDocKeys.PurchaseReturn => documentKey,
        _ => null,
    };

    public static string Notice(string reason) => "Previous balance not printed: " + reason switch
    {
        "walk_in" => "walk-in customer",
        "estimate_disabled" => "not shown on estimates",
        "draft" => "the bill is a draft",
        "uncertain" => "the account history does not settle it",
        ReasonMismatch => "the account does not match this bill",
        ReasonForbidden => "no permission for this account",
        ReasonUnreachable => "the server did not answer",
        _ => reason,
    };
}
