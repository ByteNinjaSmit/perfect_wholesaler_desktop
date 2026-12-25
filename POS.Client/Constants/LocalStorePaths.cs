using System.IO;

namespace POS.Client.Constants;

/// <summary>
/// Per-device local preference / cache files. All live in
/// <c>%AppData%\PerfectWholesaler</c> next to the session store.
/// </summary>
public static class LocalStorePaths
{
    public const string AppFolderName = "PerfectWholesaler";

    public const string DepositAccountsFile    = "deposit-accounts.json";
    public const string FirmSelectionFile      = "firm-selection.json";
    public const string BillingLookupCacheFile = "billing-lookup-cache.json";
    public const string PrintLogoFile          = "print-logo.png";
    public const string UiScaleFile            = "ui-scale.json";

    /// <summary>%AppData%\PerfectWholesaler</summary>
    public static string AppDataFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppFolderName);
}
