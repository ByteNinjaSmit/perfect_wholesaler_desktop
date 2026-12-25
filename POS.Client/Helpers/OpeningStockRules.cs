using System.Text;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.ViewModels.OpeningStock;

namespace POS.Client.Helpers;

/// <summary>
/// Client-side checks and texts of the opening stock entry. Pure (no UI, no I/O). The server
/// re-validates everything, including whole-number quantities per unit.
/// </summary>
public static class OpeningStockRules
{
    public static DateTime FinancialYearStart(DateTime today)
    {
        var year = today.Month >= OpeningStockConstants.FinancialYearStartMonth ? today.Year : today.Year - 1;
        return new DateTime(year, OpeningStockConstants.FinancialYearStartMonth, 1);
    }

    /// <summary>Cost rate prefill: the warehouse buys at the purchase rate, a store at the wholesale rate.</summary>
    public static decimal CostRateFor(Product product, bool isWarehouse) =>
        isWarehouse ? product.PurchaseRate : product.WholesaleRate;

    /// <summary>The first problem with the entry, or null when it can be saved.</summary>
    public static string? Validate(bool hasLocation, DateTime? asOfDate, DateTime today, string? reason,
                                   IReadOnlyList<OpeningStockLine> lines)
    {
        if (!hasLocation) return "Choose the location.";
        if (asOfDate is not { } date) return "Choose the as-of date.";
        if (date.Date > today.Date) return "The as-of date cannot be in the future.";
        if (date.Date < FinancialYearStart(today)) return "The as-of date must be in the current financial year.";
        if (string.IsNullOrWhiteSpace(reason)) return "Enter the reason.";
        if (lines.Count == 0) return "Add at least one product.";
        if (lines.Count > OpeningStockConstants.MaxLines)
            return $"An entry can have at most {OpeningStockConstants.MaxLines} lines.";

        foreach (var line in lines)
        {
            var missing = MissingFields(line);
            if (missing.Count > 0) return $"\"{line.Name}\": enter {string.Join(", ", missing)}. Every field marked * must be greater than 0.";
            if (line.RetailRate > line.Mrp) return $"\"{line.Name}\": retail rate cannot be above MRP.";
            if (line.WholesaleRate > line.Mrp) return $"\"{line.Name}\": wholesale rate cannot be above MRP.";
        }
        return null;
    }

    /// <summary>Required fields of a line still blank, 0 or negative: any of them makes the stock value or a bill wrong.</summary>
    public static IReadOnlyList<string> MissingFields(OpeningStockLine line) =>
        new (string Label, decimal Value)[]
        {
            ("Qty", line.Qty), ("Cost Rate", line.PurchaseRate), ("MRP", line.Mrp),
            ("Retail", line.RetailRate), ("Wholesale", line.WholesaleRate),
        }.Where(f => f.Value <= 0).Select(f => f.Label).ToList();

    public static string ConfirmationText(string locationName, IReadOnlyList<OpeningStockLine> lines,
                                          IReadOnlyList<OpeningStockWarning> warnings)
    {
        var sb = new StringBuilder();
        sb.Append($"Location: {locationName}\n");
        sb.Append($"Lines: {lines.Count}\n");
        sb.Append($"Total quantity: {lines.Sum(l => l.Qty):0.##}\n");
        sb.Append($"Total value: ₹ {lines.Sum(l => l.Value):N2}");

        if (warnings.Count > 0)
        {
            sb.Append("\n\nWarnings:");
            foreach (var warning in warnings.Take(ImportDefaults.MaxIssuesShown))
            {
                var name = lines.FirstOrDefault(l => l.ProductId == warning.ProductId)?.Name;
                sb.Append(name == null ? $"\n  {warning.Message}" : $"\n  {name}: {warning.Message}");
            }
            var hidden = warnings.Count - ImportDefaults.MaxIssuesShown;
            if (hidden > 0) sb.Append($"\n  ...and {hidden} more.");
        }

        sb.Append("\n\nAdd this stock now?");
        return sb.ToString();
    }
}
