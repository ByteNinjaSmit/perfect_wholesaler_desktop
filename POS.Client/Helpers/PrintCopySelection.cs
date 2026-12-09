using POS.Client.Constants;

namespace POS.Client.Helpers;

/// <summary>Maps the copy chosen in a "Sale Bill" print chooser to the labels of the copies to print.</summary>
public static class PrintCopySelection
{
    /// <summary>Command parameter that prints the customer copy and then the office copy.</summary>
    public const string Both = "both";

    /// <summary>"both" → customer + office; the office label → office only; anything else → the customer copy.</summary>
    public static IReadOnlyList<string> LabelsFor(string? copy)
    {
        if (string.Equals(copy, Both, StringComparison.OrdinalIgnoreCase))
            return new[] { PrintCopyLabels.Customer, PrintCopyLabels.Office };
        if (string.Equals(copy, PrintCopyLabels.Office, StringComparison.OrdinalIgnoreCase))
            return new[] { PrintCopyLabels.Office };
        return new[] { PrintCopyLabels.Customer };
    }
}
