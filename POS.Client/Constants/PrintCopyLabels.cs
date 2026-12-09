namespace POS.Client.Constants;

/// <summary>
/// Copy labels printed under the bill title ("TAX INVOICE - OFFICE COPY") so the customer's copy and the
/// shop's own copy can be told apart. An empty label prints the plain, unlabelled bill.
/// </summary>
public static class PrintCopyLabels
{
    /// <summary>Title printed on the sale invoice (thermal + A4).</summary>
    public const string TaxInvoiceTitle = "TAX INVOICE";

    public const string Customer = "CUSTOMER COPY";
    public const string Office = "OFFICE COPY";

    /// <summary>Menu captions of the Warehouse Sale List "Sale Bill" copy chooser.</summary>
    public const string CustomerMenuCaption = "Customer copy";
    public const string OfficeMenuCaption = "Office copy";
    public const string BothMenuCaption = "Both copies (customer + office)";
}
