using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>
/// Which account an advance may be paid from and whose advance it is. Used by the staff "Give Advance"
/// window and by Party Advances.
/// </summary>
public static class AdvanceRules
{
    public const string StaffBorrower = "staff";
    /// <summary>A supplier or customer.</summary>
    public const string PartyBorrower = "party";

    // Advances move money through a cash drawer or a bank account only; the mode follows the account.
    public static bool IsCashOrBank(Account account) =>
        account.Type is CashEnums.AccountCash or CashEnums.AccountBank;

    public static string ModeOf(Account? account) => account?.Type == CashEnums.AccountCash ? "cash" : "bank";

    /// <summary>The borrower's store drawer plus the accounts head office may use; a party has no store.</summary>
    public static IEnumerable<Account> PayAccounts(IEnumerable<Account> accounts, string? borrowerStoreId) =>
        accounts.Where(a => IsCashOrBank(a)
            && (string.IsNullOrEmpty(borrowerStoreId) || a.IsHeadOfficeAccount || a.IsUsableByStore(borrowerStoreId)));

    // Whose advance it is: the paying account's store. Head office money paid out of a store's shared drawer
    // is not that store's advance, unless the borrower is its own staff.
    public static string? AdvanceStoreId(Account account, string? borrowerStoreId, bool isCentralUser) =>
        account.UsedByHeadOffice && isCentralUser && !account.IsOwnedByStore(borrowerStoreId)
            ? null
            : account.Store?.Id;

    /// <summary>Why the amount cannot be paid from the chosen account; null when it can.</summary>
    public static string? Problem(Account? account, decimal amount)
    {
        if (amount <= 0) return "Advance amount must be greater than zero.";
        if (account == null) return "Choose the Cash & Bank account the advance is paid from.";
        return account.CurrentBalance + 0.001m < amount
            ? $"{account.DisplayName} holds only ₹{account.CurrentBalance:N2}."
            : null;
    }

    public static CreateAdvanceRequest Request(string borrowerType, string borrowerId, string borrowerName,
        string? borrowerStoreId, Account account, decimal amount, DateTime issueDate, DateTime? dueDate,
        string? reason, string? notes, bool isCentralUser) => new()
    {
        CounterpartyType = borrowerType,
        CounterpartyId = borrowerId,
        CounterpartyName = borrowerName,
        Amount = amount,
        PaymentMode = ModeOf(account),
        AccountId = account.Id,
        StoreId = AdvanceStoreId(account, borrowerStoreId, isCentralUser),
        IssueDate = AttendanceDayCodes.DayKey(issueDate),
        DueDate = dueDate.HasValue ? AttendanceDayCodes.DayKey(dueDate.Value) : null,
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
    };
}
