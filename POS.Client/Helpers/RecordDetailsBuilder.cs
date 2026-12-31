using System.Globalization;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Export;

namespace POS.Client.Helpers;

/// <summary>
/// The "Credit account" figures of a franchise store. A null member is a call that failed and shows as
/// "Could not load".
/// </summary>
public sealed record StoreCreditDetails(FranchiseOpeningBalance? OpeningBalance, FranchiseBranchTotals? Totals);

/// <summary>Turns a list row (store, user, role, account, payment change, exchange) into the content of the details window. Pure: no UI, no I/O.</summary>
public static class RecordDetailsBuilder
{
    public const string Empty = "-";
    public const string CouldNotLoad = "Could not load";
    public const string Active = "Active";
    public const string Inactive = "Inactive";
    public const string OwnStore = "Own store";
    public const string Franchise = "Franchise";
    public const string CentralStore = "Central";
    public const string NeverLoggedIn = "Never";
    public const string BusinessDefaultSignature = "Business default";
    public const string SignatureLabel = "Authorised Signatory";
    public const string CreditSectionTitle = "Credit account";
    public const string SystemRole = "System role";
    public const string PresetRole = "Preset role";
    public const string CustomRole = "Custom role";
    private const string LastLoginFormat = "dd/MM/yyyy hh:mm tt";

    /// <param name="users">Users of this store; null when the user list could not be loaded (the line is left out).</param>
    /// <param name="credit">Franchise credit figures; null when the section does not apply or may not be seen.</param>
    public static RecordDetails ForStore(Store store, IReadOnlyList<AppUser>? users, StoreCreditDetails? credit)
    {
        var details = new List<DetailLine> { Line("Type", store.IsFranchise ? Franchise : OwnStore) };
        if (store.IsFranchise) details.Add(Line("GSTIN", store.Gstin));
        details.Add(Line("Phone", store.Contact?.Phone));
        details.Add(Line("Email", store.Contact?.Email));
        details.Add(Line("Manager", store.Manager?.Name));
        if (users != null) details.Add(Line("Users", string.Join(Environment.NewLine, users.Select(UserWithRole))));
        var hasSignature = !string.IsNullOrWhiteSpace(store.Signature);
        if (!hasSignature) details.Add(Line(SignatureLabel, BusinessDefaultSignature));

        var sections = new List<DetailSection>
        {
            new("Store", details),
            new("Address", new[]
            {
                Line("Address", store.Address?.FullAddress),
                Line("City", store.Address?.City),
                Line("State", store.Address?.State),
                Line("Pincode", store.Address?.Pincode),
            }),
        };
        if (credit != null) sections.Add(CreditSection(credit));

        return new RecordDetails(Text(store.Name), Status(store.IsActive), sections)
        {
            ImageCaption = hasSignature ? SignatureLabel : string.Empty,
            ImageUrl = hasSignature ? store.Signature : string.Empty,
        };
    }

    /// <summary>A user's details. Nothing about the password is ever included.</summary>
    public static RecordDetails ForUser(AppUser user, string? roleDescription) =>
        new(Text(user.Name), Status(user.IsActive), new[]
        {
            new DetailSection("User", new[]
            {
                Line("Name", user.Name),
                Line("Username", user.Username),
                Line("Email", user.Email),
                Line("Mobile", user.Mobile),
                Line("Role", user.Role?.Name),
                Line("Role description", roleDescription),
                Line("Store", user.Store is { HasValue: true } ? user.Store.Name : CentralStore),
                Line("Last login", user.LastLoginAt?.ToString(LastLoginFormat, CultureInfo.InvariantCulture) ?? NeverLoggedIn),
            }),
        });

    /// <summary>A Cash &amp; Bank account. Bank and UPI lines appear only for the account type that has them.</summary>
    public static RecordDetails ForAccount(Account account)
    {
        var lines = new List<DetailLine>
        {
            Line("Account name", account.Name),
            Line("Type", account.TypeLabel),
            Line("Belongs to", account.OwnerText),
        };
        if (!account.IsCash)
        {
            lines.Add(Line("Account holder", account.AccountHolderName));
            lines.Add(Line("Bank name", account.BankName));
            lines.Add(Line("Branch", account.BranchName));
            lines.Add(Line("Account number", account.AccountNumber));
            lines.Add(Line("IFSC", account.Ifsc));
            lines.Add(Line("UPI ID", account.UpiId));
        }
        lines.Add(Line("Notes", account.Notes));

        return new RecordDetails(Text(account.Name), Status(account.IsActive), new[]
        {
            new DetailSection("Account", lines),
            new DetailSection("Balance", new[]
            {
                Line("Current balance", ExportFormatting.FormatInr(account.CurrentBalance)),
                Line("Opening balance", account.OpeningBalance is { } opening ? ExportFormatting.FormatInr(opening) : null),
                Line("Opening date", account.OpeningDate is { } date ? ExportFormatting.FormatDate(date.ToLocalTime()) : null),
            }),
        });
    }

    public static RecordDetails ForRole(Role role)
    {
        var chips = RolePermissionSummary.Build(role.Permissions)
            .Select(c => Line(c.Area, PermissionChip.AccessLabel(c.Access)))
            .ToList();
        if (chips.Count == 0) chips.Add(Line("Access", null));

        var type = role.IsSystem ? SystemRole : role.IsPreset ? PresetRole : CustomRole;
        return new RecordDetails(Text(role.Name), type, new[]
        {
            new DetailSection("Role", new[] { Line("Name", role.Name), Line("Description", role.Description) }),
            new DetailSection("Access summary", chips),
        })
        {
            Permissions = ModuleTable(role.Permissions),
        };
    }

    /// <summary>Every catalogue module plus any unknown key of the role: granted ones first, the rest after.</summary>
    private static IReadOnlyList<DetailPermission> ModuleTable(IReadOnlyList<ModulePermission> permissions)
    {
        ModulePermission? Find(string key) =>
            permissions.FirstOrDefault(p => string.Equals(p.Module, key, StringComparison.OrdinalIgnoreCase));

        var unknown = permissions
            .Where(p => !ModuleCatalog.All.Any(m => string.Equals(m.Key, p.Module, StringComparison.OrdinalIgnoreCase)))
            .Select(p => new ModuleInfo(p.Module, p.Module));

        return ModuleCatalog.All.Concat(unknown)
            .Select(m =>
            {
                var p = Find(m.Key);
                return new DetailPermission(m.Label, p?.Create == true, p?.Read == true, p?.Update == true,
                    p?.Delete == true, p?.Export == true);
            })
            .OrderByDescending(row => row.HasAccess) // stable: catalogue order inside each half
            .ToList();
    }

    private static DetailSection CreditSection(StoreCreditDetails credit)
    {
        var balance = credit.OpeningBalance;
        var totals = credit.Totals;
        return new DetailSection(CreditSectionTitle, new[]
        {
            Line("Opening credit", balance == null ? CouldNotLoad : OpeningCredit(balance.Amount)),
            Line("As of date", balance == null ? CouldNotLoad
                : balance.AsOfDate is { } asOf ? ExportFormatting.FormatDate(asOf) : Empty),
            Line("Sales", Money(totals?.Sales)),
            Line("Received", Money(totals?.Received)),
            Line("Outstanding", Money(totals?.Outstanding)),
        });
    }

    private static string OpeningCredit(decimal amount) =>
        amount < 0 ? $"Advance {ExportFormatting.FormatInr(-amount)}" : ExportFormatting.FormatInr(amount);

    private static string Money(decimal? amount) => amount is { } value ? ExportFormatting.FormatInr(value) : CouldNotLoad;

    private static string UserWithRole(AppUser user) =>
        string.IsNullOrWhiteSpace(user.RoleName) ? user.Name : $"{user.Name} ({user.RoleName})";

    private static string Status(bool isActive) => isActive ? Active : Inactive;

    private static DetailLine Line(string label, string? value) => new(label, Text(value));

    private static string Text(string? value) => string.IsNullOrWhiteSpace(value) ? Empty : value.Trim();

    /// <summary>One saved payment change (Change Bill Payments ▸ Change history).</summary>
    public static RecordDetails ForCorrection(CorrectionHistoryRow row) =>
        new($"{row.TypeLabel} {row.RefNo}", $"Changed on {row.DateDisplay}", new[]
        {
            new DetailSection("Change", new[]
            {
                Line("Bill date", row.BillDate?.ToString("dd-MMM-yyyy", CultureInfo.CurrentCulture)),
                Line("Party", row.PartyName),
                Line("Mobile", row.PartyMobile),
                Line("Store", row.StoreName),
                Line("Bill total", ExportFormatting.FormatInr(row.Total)),
                Line("Reason", row.Reason),
                Line("Changed by", row.ChangedByName),
            }),
            PaymentSection("Before", row.Before),
            PaymentSection("After", row.After),
        });

    private static DetailSection PaymentSection(string title, CorrectionSnapshot payment)
    {
        var lines = new List<DetailLine>
        {
            Line("Cash", ExportFormatting.FormatInr(payment.Cash)),
            Line("UPI / Bank", ExportFormatting.FormatInr(payment.Online)),
            Line("Credit", ExportFormatting.FormatInr(payment.Credit)),
        };
        lines.AddRange(payment.Legs.Select(l => Line(Text(l.AccountName), ExportFormatting.FormatInr(l.Amount))));
        return new DetailSection(title, lines);
    }

    /// <summary>One cash ↔ online exchange.</summary>
    public static RecordDetails ForExchange(CashExchange exchange)
    {
        var lines = new List<DetailLine>
        {
            Line("Date", exchange.ExchangeDateDisplay),
            Line("Store", exchange.StoreName),
            Line("Direction", exchange.DirectionLabel),
            Line("Amount", ExportFormatting.FormatInr(exchange.Amount)),
            Line("Cash account", exchange.CashAccountName),
            Line("Online account", exchange.OnlineAccountName),
            Line("Online mode", exchange.OnlineModeLabel),
            Line("UTR / reference", exchange.OnlineRef),
            Line("Customer", exchange.PartyName),
            Line("Mobile", exchange.PartyMobile),
            Line("Notes", exchange.Notes),
            Line("Created by", exchange.CreatedByName),
        };
        var sections = new List<DetailSection> { new("Exchange", lines) };
        if (exchange.IsCancelled)
        {
            sections.Add(new DetailSection("Cancelled", new[]
            {
                Line("Cancelled on", exchange.CancelledAt?.ToString(LastLoginFormat, CultureInfo.InvariantCulture)),
                Line("Reason", exchange.CancelReason),
            }));
        }
        return new RecordDetails($"{exchange.DirectionLabel} · {ExportFormatting.FormatInr(exchange.Amount)}", exchange.StatusLabel, sections);
    }
}
