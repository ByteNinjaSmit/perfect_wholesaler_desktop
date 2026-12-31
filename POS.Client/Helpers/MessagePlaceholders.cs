using System.Globalization;
using System.Text.RegularExpressions;
using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>A word in curly brackets that is replaced by the recipient's own detail.</summary>
public sealed record MessagePlaceholder(string Token, string Label);

/// <summary>Filling and checking the placeholders of a message text.</summary>
public static class MessagePlaceholders
{
    public const string Name = "{name}";
    public const string Business = "{business}";
    public const string Store = "{store}";
    public const string Due = "{due}";
    public const string LastBill = "{last_bill}";
    public const string LastBillDate = "{last_bill_date}";
    public const string BillLink = "{bill_link}";

    private const string UnnamedCustomer = "Customer";
    private const string DateFormat = "dd MMM yyyy";

    public static readonly IReadOnlyList<MessagePlaceholder> All = new[]
    {
        new MessagePlaceholder(Name, "Name"), new MessagePlaceholder(Business, "Business"),
        new MessagePlaceholder(Store, "Store"), new MessagePlaceholder(Due, "Due amount"),
        new MessagePlaceholder(LastBill, "Last bill no"), new MessagePlaceholder(LastBillDate, "Last bill date"),
        new MessagePlaceholder(BillLink, "Bill link"),
    };

    private static readonly Regex Token = new(@"\{[^{}\r\n]*\}", RegexOptions.Compiled);

    /// <summary>The text as this recipient will read it. An unknown word in brackets is left as typed.</summary>
    public static string Fill(string? template, MessageRecipient recipient, string business) =>
        Token.Replace(template ?? string.Empty, match => Value(match.Value, recipient, business) ?? match.Value);

    /// <summary>Words in brackets the app does not know (the server refuses them on save).</summary>
    public static IReadOnlyList<string> Unknown(string? template) =>
        Tokens(template).Where(t => All.All(p => p.Token != t)).ToList();

    /// <summary>One line per detail the text asks for and this recipient does not have.</summary>
    public static IReadOnlyList<string> Missing(string? template, MessageRecipient recipient, string business) =>
        Tokens(template).Where(t => Value(t, recipient, business) is { Length: 0 }).Select(Problem).ToList();

    /// <summary>A payment text for somebody who owes nothing: it must not go out.</summary>
    public static bool AsksForNothingDue(string? template, MessageRecipient recipient) =>
        recipient.Due is not > 0 && Tokens(template).Contains(Due);

    private static IEnumerable<string> Tokens(string? template) =>
        Token.Matches(template ?? string.Empty).Select(m => m.Value).Distinct();

    // Null = not a placeholder; empty = this recipient has nothing to put there.
    private static string? Value(string token, MessageRecipient r, string business) => token switch
    {
        Name => string.IsNullOrWhiteSpace(r.Name) ? UnnamedCustomer : r.Name.Trim(),
        Business => business,
        Store => string.IsNullOrWhiteSpace(r.StoreName) ? business : r.StoreName.Trim(),
        Due => r.Due is > 0 ? SessionMoney.Compact(r.Due.Value) : string.Empty,
        LastBill => r.LastBillNo.Trim(),
        LastBillDate => r.LastBillDate?.ToString(DateFormat, CultureInfo.InvariantCulture) ?? string.Empty,
        BillLink => r.BillLink.Trim(),
        _ => null,
    };

    private static string Problem(string token) => token switch
    {
        Due => "Nothing is due from this customer. Skip, or choose another message.",
        BillLink => "There is no bill link for this customer: {bill_link} will be blank.",
        _ => $"Nothing to put in {token} for this customer: it will be blank.",
    };
}
