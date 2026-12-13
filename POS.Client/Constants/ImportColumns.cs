namespace POS.Client.Constants;

/// <summary>How a column participates in header validation.</summary>
public enum ImportColumnRule
{
    /// <summary>Column must exist and every data row must carry a value.</summary>
    Required,

    /// <summary>At least one identifier column (Barcode or ProductName) must exist and each row needs one value.</summary>
    Identifier,

    /// <summary>Column may be absent or blank; a present value is validated.</summary>
    Optional,
}

/// <summary>One column of a bulk import workbook (single source of truth for header, aliases, template).</summary>
public sealed record ImportColumn(
    string Key,
    string Header,
    ImportColumnRule Rule,
    string Description,
    string Example,
    params string[] Aliases);

/// <summary>Values shared by every "import from Excel" screen.</summary>
public static class ImportDefaults
{
    public const string InstructionsSheetName = "Instructions";
    public const string ExcelFilter           = "Excel workbook (*.xlsx)|*.xlsx";

    /// <summary>How many per-row problems a summary popup lists before collapsing the rest.</summary>
    public const int MaxIssuesShown = 10;
}
