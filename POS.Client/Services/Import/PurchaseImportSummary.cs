using System.Text;
using POS.Client.Constants;
using POS.Client.Models;

namespace POS.Client.Services.Import;

/// <summary>Builds the user-facing import summary text (UI-free, so it is testable).</summary>
public static class PurchaseImportSummary
{
    public static string Format(PurchaseImportResult result)
    {
        var sb = new StringBuilder();
        sb.Append($"{result.ImportedCount} row(s) imported, {result.SkippedCount} skipped.");

        if (result.ImportedCount > 0)
            sb.Append("\nReview the items in the grid, then save the bill as usual.");

        if (result.SkippedCount == 0) return sb.ToString();

        sb.Append("\n\nSkipped rows:");
        foreach (var issue in result.Issues.Take(PurchaseImportColumns.MaxIssuesShown))
            sb.Append($"\n  Row {issue.RowNumber}: {issue.Reason}");

        var hidden = result.SkippedCount - PurchaseImportColumns.MaxIssuesShown;
        if (hidden > 0) sb.Append($"\n  ...and {hidden} more.");
        return sb.ToString();
    }
}
