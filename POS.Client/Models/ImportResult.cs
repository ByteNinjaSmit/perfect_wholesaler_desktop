namespace POS.Client.Models;

/// <summary>A row that was skipped, with the Excel row number and why.</summary>
public sealed record ImportIssue(int RowNumber, string Reason);

/// <summary>Row accounting shared by every Excel import.</summary>
public abstract class ImportResult
{
    public List<ImportIssue> Issues { get; } = new();

    /// <summary>Non-blank data rows found in the sheet.</summary>
    public int TotalRows { get; set; }

    public int SkippedCount => Issues.Count;
}
