namespace POS.Client.Constants;

/// <summary>Fixed values of the Help content file and window.</summary>
public static class HelpContentKeys
{
    /// <summary>Screen entry meaning "applies on every screen".</summary>
    public const string GlobalScreen = "*";
    /// <summary>Id of the Global &amp; Navigation section (fallback for unknown screens).</summary>
    public const string GlobalSectionId = "global";
    /// <summary>Separator between alternative RBAC modules in a section's module value.</summary>
    public const char ModuleSeparator = '|';
    /// <summary>File name of the embedded Help JSON.</summary>
    public const string ResourceFileName = "help-content.json";
    /// <summary>Delay before typing in the Help search box filters the lists.</summary>
    public const int SearchDebounceMs = 200;
}
