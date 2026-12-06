namespace POS.Client.Constants;

/// <summary>Staff Settlement screen: endpoints, settlement types and user-facing text.</summary>
public static class StaffSettlementConstants
{
    public const string Endpoint = "staff-settlements";
    public const string BalancesEndpoint = "staff-settlements/balances";
    public const string InvoicePreviewEndpoint = "staff-settlements/invoice-preview";
    public const string ReceiveEndpoint = "staff-settlements/receive";

    public const string DirectionPay = "pay";
    public const string DirectionReceive = "receive";

    public const string TypeCash = "cash";
    public const string TypeBank = "bank";
    public const string TypeUpi = "upi";
    public const string TypeCheque = "cheque";
    public const string TypeExchange = "exchange";

    public sealed record TypeOption(string Value, string Label)
    {
        public override string ToString() => Label;
    }

    public static readonly IReadOnlyList<TypeOption> TypeOptions = new[]
    {
        new TypeOption(TypeCash, "Cash"),
        new TypeOption(TypeBank, "Bank"),
        new TypeOption(TypeUpi, "UPI"),
        new TypeOption(TypeCheque, "Cheque"),
        new TypeOption(TypeExchange, "Exchange (Goods)"),
    };

    public static string TypeLabel(string value) =>
        TypeOptions.FirstOrDefault(o => o.Value == value)?.Label ?? value;

    /// <summary>Money-in types: a staff member pays their credit back in money, never in goods.</summary>
    public static readonly IReadOnlyList<TypeOption> ReceiveTypeOptions =
        TypeOptions.Where(o => o.Value != TypeExchange).ToList();

    public const string ScreenTitle = "Staff Settlement";
    public const int PreviewDebounceMs = 300;
    public const string PreviewFailed = "Could not load the salary preview.";
    public const string ReceiveTitle = "Receive Staff Credit";
    public const string NoCredit = "This staff member owes nothing.";
    public const string PayTitle = "Settle Staff";
    public const decimal MoneyEpsilon = 0.01m;
    public const string NoPayable = "This staff member has no unpaid salary. Use Exchange (Goods) to record goods taken as credit, or Cash Advance to give money.";
}
