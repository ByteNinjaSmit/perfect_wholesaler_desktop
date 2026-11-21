namespace POS.Client.Constants;

/// <summary>Limits and defaults for the tabular (Excel / PDF) export engine.</summary>
public static class ExportLimits
{
    /// <summary>Rows requested per page while exporting (the server maximum).</summary>
    public const int FetchPageSize = 100;

    public const int MaxRowsExcel = 50_000;
    public const int MaxRowsPdf   = 3_000;

    /// <summary>Folder (under Documents) used until the user picks another one.</summary>
    public static readonly string DefaultFolder = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        "PerfectWholesaler", "Exports");

    /// <summary>Time-zone suffix printed after generated-at timestamps.</summary>
    public const string IstSuffix = "IST";
}
