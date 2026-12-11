using POS.Client.Constants;
using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>
/// Process-wide cache of the business "print template per document" choice
/// (Settings ▸ Business ▸ Print). Every print window reads its layout from here
/// instead of hard-coding a paper size. Refreshed after login and whenever the
/// print settings are saved.
/// </summary>
public static class PrintTemplateSettings
{
    private static PrintSettings _current = new();

    /// <summary>Replace the cache from a freshly loaded business profile.</summary>
    public static void Load(Business? business) => Set(business?.Settings?.PrintSettings);

    /// <summary>Replace the cache directly (after a Settings save).</summary>
    public static void Set(PrintSettings? settings) => _current = settings ?? new PrintSettings();

    public static string SaleInvoice    => Resolve(_current.SaleInvoice,    PrintTemplates.Thermal80mm);
    public static string SaleEstimate   => Resolve(_current.SaleEstimate,   PrintTemplates.Thermal80mm);
    public static string Purchase       => Resolve(_current.Purchase,       PrintTemplates.A4Portrait);
    public static string SaleReturn     => Resolve(_current.SaleReturn,     PrintTemplates.Thermal80mm);
    public static string PurchaseReturn => Resolve(_current.PurchaseReturn, PrintTemplates.A4Portrait);
    public static string WarehouseSale     => Resolve(_current.WarehouseSale,     PrintTemplates.A4Portrait);
    public static string FranchiseSale     => Resolve(_current.FranchiseSale,     PrintTemplates.A4Portrait);
    public static string FranchisePurchase => Resolve(_current.FranchisePurchase, PrintTemplates.A4Portrait);

    /// <summary>True when the given template id is one of the A4 paper layouts (incl. legacy "a5_*" ids).</summary>
    public static bool IsA4(string template)
        => PrintTemplates.Normalize(template) is PrintTemplates.A4Portrait or PrintTemplates.A4Kot;

    private static string Resolve(PrintModuleSetting? setting, string fallback)
        => PrintTemplates.Normalize(setting?.Template) ?? fallback;
}
