using System.Text;
using POS.Client.Constants;
using POS.Client.Models;

namespace POS.Client.Services.Import;

/// <summary>"N imported, M skipped" text with the first few skip reasons.</summary>
public static class ImportSummary
{
    public static string Format(ImportResult result, int importedCount, string nextStep)
    {
        var sb = new StringBuilder();
        sb.Append($"{importedCount} row(s) imported, {result.SkippedCount} skipped.");

        if (importedCount > 0)
            sb.Append('\n').Append(nextStep);

        if (result.SkippedCount == 0) return sb.ToString();

        sb.Append("\n\nSkipped rows:");
        foreach (var issue in result.Issues.Take(ImportDefaults.MaxIssuesShown))
            sb.Append($"\n  Row {issue.RowNumber}: {issue.Reason}");

        var hidden = result.SkippedCount - ImportDefaults.MaxIssuesShown;
        if (hidden > 0) sb.Append($"\n  ...and {hidden} more.");
        return sb.ToString();
    }
}
