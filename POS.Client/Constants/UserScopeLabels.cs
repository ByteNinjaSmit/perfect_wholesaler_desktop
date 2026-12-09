namespace POS.Client.Constants;

/// <summary>Texts of the Settings ▸ Users "Store Scope" picker.</summary>
public static class UserScopeLabels
{
    /// <summary>The "no store" choice: a central (head-office) user, the only kind that may use warehouse screens.</summary>
    public const string CentralOption = "— Central / Warehouse (no store) —";

    public const string CentralScopeHint =
        "Warehouse roles must be assigned to central users (choose \"Central / Warehouse (no store)\"). " +
        "Store users are rejected by the server on the warehouse screens.";
}
