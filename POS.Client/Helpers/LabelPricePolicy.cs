using POS.Client.Models.Labels;
using POS.Client.Services.Interfaces;

namespace POS.Client.Helpers;

/// <summary>
/// Single rule set for the price on barcode labels: only the retail rate is ever printed
/// (never wholesale or purchase, and no fallback to another rate), and only head-office
/// users may hide it. Unresolved permissions are treated as a store user.
/// </summary>
public static class LabelPricePolicy
{
    public const string RetailMissingHint = "Retail rate not set";

    public static decimal? RetailOnly(decimal retailRate) => retailRate > 0 ? retailRate : null;

    public static string PriceText(decimal? retailRate) =>
        retailRate is > 0 ? $"₹{retailRate:0.00}" : string.Empty;

    public static bool CanHidePrice(IPermissionService? permissions) => permissions?.IsCentralUser == true;

    public static bool EffectiveHide(bool requested, IPermissionService? permissions) =>
        requested && CanHidePrice(permissions);

    /// <summary>A store user may only print with a template that shows the retail rate on the label.</summary>
    public static bool IsStoreUsable(LabelTemplate template) =>
        template.Elements?.Any(e =>
            e.Kind == LabelElementKind.RetailRate
            && e.Visible
            && e.WidthMm > 0 && e.HeightMm > 0
            && e.XMm >= 0 && e.XMm < template.WidthMm
            && e.YMm >= 0 && e.YMm < template.HeightMm) == true;

    /// <summary>Templates the signed-in user may print with.</summary>
    public static IReadOnlyList<LabelTemplate> AllowedTemplates(
        IEnumerable<LabelTemplate> templates, IPermissionService? permissions) =>
        CanHidePrice(permissions) ? templates.ToList() : templates.Where(IsStoreUsable).ToList();
}
