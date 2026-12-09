using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>Which customer field a failed rule belongs to (the screen focuses it).</summary>
public enum CustomerField
{
    None,
    Name,
    Mobile,
}

/// <summary>Outcome of a Warehouse Selling rule check.</summary>
public sealed record SaleRuleResult(bool Ok, string Message, CustomerField Field = CustomerField.None)
{
    public static readonly SaleRuleResult Valid = new(true, string.Empty);
    public static SaleRuleResult Fail(string message, CustomerField field = CustomerField.None) => new(false, message, field);
}

/// <summary>
/// The single client-side home of the Warehouse Selling bill rules. Mirrors the server's
/// <c>warehouseSaleCreateSchema</c> so a value accepted here is never rejected there:
/// a confirmed warehouse bill needs a real English customer name + a valid mobile, and every
/// line a rate. Held (draft) bills are exempt from the customer rules, exactly as on the server.
/// </summary>
public static class WarehouseSaleValidator
{
    /// <summary>Customer rules: English name (2-100 chars, not "Walk-in") then a valid 10-digit mobile.</summary>
    public static SaleRuleResult ValidateCustomer(string? name, string? mobile)
    {
        var nameProblem = IndianFormats.EnglishNameProblem(name);
        if (nameProblem != null) return SaleRuleResult.Fail(nameProblem, CustomerField.Name);

        if (!IndianFormats.IsValidRequiredMobile(mobile))
            return SaleRuleResult.Fail(IndianFormats.RequiredMobileMessage, CustomerField.Mobile);

        return SaleRuleResult.Valid;
    }

    /// <summary>Every line must carry a rate: "Line N has no rate (wholesale rate not set)". N is 1-based.</summary>
    public static SaleRuleResult ValidateLines(IEnumerable<SaleInvoiceItem> items)
    {
        int line = 0;
        foreach (var item in items)
        {
            line++;
            if (!(item.TaxableRate > 0m))
                return SaleRuleResult.Fail($"Line {line} has no rate (wholesale rate not set)");
        }
        return SaleRuleResult.Valid;
    }

    /// <summary>Whole-bill check used before the server call. Held bills skip the customer rules.</summary>
    public static SaleRuleResult Validate(string? name, string? mobile, IEnumerable<SaleInvoiceItem> items, bool isDraft)
    {
        if (!isDraft)
        {
            var customer = ValidateCustomer(name, mobile);
            if (!customer.Ok) return customer;
        }
        return ValidateLines(items);
    }

    /// <summary>Name as sent to the server: whitespace collapsed (the server normalises the same way).</summary>
    public static string NormalizeName(string? name) => IndianFormats.NormalizePersonName(name);

    /// <summary>Mobile as sent to the server: +91 / 91 / 0 prefix and separators dropped.</summary>
    public static string NormalizeMobile(string? mobile) => IndianFormats.NormalizeMobile(mobile?.Trim());
}
