using System.Text;
using POS.Client.Constants;
using POS.Client.ViewModels.StockReduction;

namespace POS.Client.Helpers;

/// <summary>
/// Client-side checks and texts of the stock reduction entry. Pure (no UI, no I/O). The server
/// re-validates everything, including the available stock.
/// </summary>
public static class StockReductionRules
{
    /// <summary>The first problem with the entry, or null when its stock can be checked.</summary>
    public static string? Validate(bool hasLocation, DateTime? date, DateTime today, string? reason,
                                   IReadOnlyList<StockReductionLine> lines)
    {
        if (!hasLocation) return "Choose the location.";
        if (date is not { } day) return "Choose the date.";
        if (day.Date > today.Date) return "The date cannot be in the future.";
        if (day.Date < OpeningStockRules.FinancialYearStart(today)) return "The date must be in the current financial year.";
        if (string.IsNullOrWhiteSpace(reason)) return "Enter the reason.";
        if (lines.Count == 0) return "Add at least one product.";
        if (lines.Count > StockReductionConstants.MaxLines)
            return $"An entry can have at most {StockReductionConstants.MaxLines} lines.";

        var empty = lines.FirstOrDefault(l => l.Qty <= 0);
        return empty == null ? null : $"\"{empty.Name}\": quantity must be greater than 0.";
    }

    /// <summary>Names the lines that ask for more than the available stock (or whose stock is unknown), or null.</summary>
    public static string? StockProblem(string locationName, IReadOnlyList<StockReductionLine> lines)
    {
        var unknown = lines.Where(l => l.Available == null).Select(l => l.Name).ToList();
        if (unknown.Count > 0)
            return $"The stock at {locationName} could not be checked for:{List(unknown)}\n\nPlease try again.";

        var shortLines = lines.Where(l => l.IsShort)
            .Select(l => $"{l.Name}: available {l.Available:0.###}, entered {l.Qty:0.###}")
            .ToList();
        return shortLines.Count == 0 ? null : $"Not enough stock at {locationName}:{List(shortLines)}";
    }

    public static string ConfirmationText(string locationName, IReadOnlyList<StockReductionLine> lines) =>
        $"Location: {locationName}\n"
        + $"Lines: {lines.Count}\n"
        + $"Total quantity: {lines.Sum(l => l.Qty):0.###}\n\n"
        + "This removes the stock now.\n\nContinue?";

    private static string List(IReadOnlyList<string> entries)
    {
        var sb = new StringBuilder();
        foreach (var entry in entries.Take(ImportDefaults.MaxIssuesShown)) sb.Append($"\n  {entry}");

        var hidden = entries.Count - ImportDefaults.MaxIssuesShown;
        if (hidden > 0) sb.Append($"\n  ...and {hidden} more.");
        return sb.ToString();
    }
}
