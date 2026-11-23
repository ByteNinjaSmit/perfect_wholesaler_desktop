namespace POS.Client.Constants;

/// <summary>
/// Stable ids of the shortcuts registered in the Help content
/// (Resources/Help/help-content.json). The JSON is the single source of truth
/// for key/modifier values; code refers to a shortcut only by these ids.
/// </summary>
public static class ShortcutIds
{
    public const string Help        = "global.help";
    public const string HelpAlt     = "global.helpAlt";
    public const string ExportExcel = "export.excel";
    public const string ExportPdf   = "export.pdf";
    public const string LabelDesigner = "labelDesigner.open";
}

/// <summary>Well-known section targets passed to the Help window.</summary>
public static class HelpTargets
{
    /// <summary>Opens Help on the how-to topics instead of the current screen's shortcuts.</summary>
    public const string HowTo = "howto";
}
