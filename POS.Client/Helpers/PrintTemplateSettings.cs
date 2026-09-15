using System.Linq;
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
    public static string Purchase       => Resolve(_current.Purchase,       PrintTemplates.A5Portrait);
    public static string SaleReturn     => Resolve(_current.SaleReturn,     PrintTemplates.Thermal80mm);
    public static string PurchaseReturn => Resolve(_current.PurchaseReturn, PrintTemplates.A5Portrait);

    /// <summary>True when the given template id is one of the A5 paper layouts.</summary>
    public static bool IsA5(string template)
        => template is PrintTemplates.A5Portrait or PrintTemplates.A5Kot;

    private static string Resolve(PrintModuleSetting? setting, string fallback)
    {
        var t = setting?.Template;
        return !string.IsNullOrWhiteSpace(t) && PrintTemplates.All.Contains(t) ? t! : fallback;
    }
}
