namespace POS.Client.Constants;

/// <summary>Endpoints and values of Staff Bonus (mirrors the server's staff-bonus module).</summary>
public static class StaffBonusConstants
{
    public const string Endpoint = "staff-bonus";
    public const string InvoicePreviewEndpoint = "staff-bonus/invoice-preview";

    public const string MethodCashBank = "cash_bank";
    public const string MethodGoods = "goods";

    public const string ScreenTitle = "Staff Bonus";
    public const string PaidSeparately = "Bonus paid separately";
    public const int PageSize = 100;
    public const int StaffPickerSize = 200;
    public const int MaxLegs = 5;

    public static string MethodLabel(string method) => method == MethodGoods ? "Exchange (Goods)" : "Cash & Bank";
}
