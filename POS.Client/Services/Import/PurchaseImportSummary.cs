using POS.Client.Models;

namespace POS.Client.Services.Import;

/// <summary>Builds the user-facing purchase import summary text (UI-free, so it is testable).</summary>
public static class PurchaseImportSummary
{
    public static string Format(PurchaseImportResult result)
        => ImportSummary.Format(result, result.ImportedCount, "Review the items in the grid, then save the bill as usual.");
}
