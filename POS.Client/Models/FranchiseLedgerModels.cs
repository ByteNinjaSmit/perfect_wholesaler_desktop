using System.Globalization;
using System.Text.Json.Serialization;
using POS.Client.Helpers;

namespace POS.Client.Models;

/// <summary>Response of <c>GET /franchise-sales/branches/:storeId/ledger</c>.</summary>
public class FranchiseLedger : DetailedLedger
{
    [JsonPropertyName("party")] public FranchiseLedgerParty Party { get; set; } = new();
}

public class FranchiseLedgerParty
{
    [JsonPropertyName("storeId")] public string StoreId { get; set; } = string.Empty;
    [JsonPropertyName("name")]    public string Name { get; set; } = string.Empty;
    [JsonPropertyName("group")]   public string Group { get; set; } = string.Empty;
    [JsonPropertyName("mobile")]  public string? Mobile { get; set; }
}

/// <summary>
/// The branch's balance from before this software (<c>/opening-balance</c>): positive = the branch owes head office,
/// negative = an advance from the branch.
/// </summary>
public class FranchiseOpeningBalance
{
    public const int NoteMaxLength = 200;
    public const string AmountMessage = "Enter the amount as a number (0 or more, at most 2 decimals).";
    public const string DateMessage = "Choose the as-of date.";
    public const string FutureDateMessage = "The as-of date cannot be in the future.";
    public const string ReceivedCaption = "Already received: ₹ ";

    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("asOf")]   public string? AsOf { get; set; }
    [JsonPropertyName("note")]   public string? Note { get; set; }

    [JsonIgnore] public DateTime? AsOfDate => LedgerDates.Parse(AsOf);

    /// <summary>Money already received against this old balance. Server-computed: read only, never sent back.</summary>
    [JsonIgnore] public decimal Received { get; set; }

    /// <summary>Read side of <see cref="Received"/>: a set-only property is deserialised but never serialised.</summary>
    [JsonPropertyName("received")] public decimal ReceivedFromServer { set => Received = value; }

    /// <summary>"Already received: ₹ x" for the entry dialog; empty while nothing was received.</summary>
    [JsonIgnore] public string ReceivedText => Received > 0m ? $"{ReceivedCaption}{Received:N2}" : string.Empty;

    /// <summary>Validates the dialog input; the sign comes from the "who owes whom" choice, never from typing a minus.</summary>
    public static bool TryCreate(string? amountText, bool isAdvance, DateTime? asOf, string? note, DateTime today,
        out FranchiseOpeningBalance result, out string error)
    {
        result = new FranchiseOpeningBalance();
        error = string.Empty;
        const NumberStyles styles = NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands
                                    | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite;
        if (!decimal.TryParse(amountText, styles, CultureInfo.InvariantCulture, out var amount)
            || decimal.Round(amount, 2) != amount)
        {
            error = AmountMessage;
            return false;
        }
        if (asOf is not { } date) { error = DateMessage; return false; }
        if (date.Date > today.Date) { error = FutureDateMessage; return false; }

        result.Amount = isAdvance && amount != 0 ? -amount : amount;
        result.AsOf = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        result.Note = (note ?? string.Empty).Trim();
        return true;
    }
}
