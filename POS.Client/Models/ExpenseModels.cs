using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using POS.Client.Constants;
using POS.Client.Helpers;

namespace POS.Client.Models;

// ── Expense Account (vendor / person owed) ────────────────────────────────────
public class ExpenseAccount
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("storeId")] public PopulatedRef? Store { get; set; }
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("category")] public string Category { get; set; } = string.Empty;
    [JsonPropertyName("contactPerson")] public string ContactPerson { get; set; } = string.Empty;
    [JsonPropertyName("phone")] public string Phone { get; set; } = string.Empty;
    [JsonPropertyName("email")] public string Email { get; set; } = string.Empty;
    [JsonPropertyName("address")] public string Address { get; set; } = string.Empty;
    [JsonPropertyName("openingBalance")] public decimal OpeningBalance { get; set; }
    [JsonPropertyName("totalExpense")] public decimal TotalExpense { get; set; }
    [JsonPropertyName("totalPaid")] public decimal TotalPaid { get; set; }
    [JsonPropertyName("currentOutstanding")] public decimal CurrentOutstanding { get; set; }
    /// <summary>Vendor credit (goods exchanged above what was owed); consumed by new expenses.</summary>
    [JsonPropertyName("advanceBalance")] public decimal AdvanceBalance { get; set; }
    [JsonPropertyName("status")] public string Status { get; set; } = "no_due";
    [JsonPropertyName("isActive")] public bool IsActive { get; set; } = true;
    [JsonPropertyName("notes")] public string Notes { get; set; } = string.Empty;
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] [JsonPropertyName("createdAt")] public DateTime? CreatedAt { get; set; }

    // Scope: null storeId → business-level; else the store name.
    public string ScopeLabel => Store != null && Store.HasValue ? Store.Name : "Business (Global)";
    public string? ScopeStoreId => Store != null && Store.HasValue ? Store.Id : null;

    public bool HasCredit => AdvanceBalance > 0.005m;

    /// <summary>Figures for the selected reporting period (null when no range was requested = lifetime).</summary>
    [JsonPropertyName("period")] public AccountPeriodFigures? Period { get; set; }

    // Grid / export figures: the period's when a range is active, else lifetime.
    public decimal ListExpense => Period?.Expense ?? TotalExpense;
    public decimal ListPaid => Period?.Paid ?? TotalPaid;
    /// <summary>Net owed (negative = vendor credit) at the end of the period; live balance without a range.</summary>
    public decimal ListBalance => Period?.Balance ?? (CurrentOutstanding - AdvanceBalance);
    public decimal ListOutstanding => ListBalance > 0 ? ListBalance : 0m;
    public decimal ListCredit => ListBalance < 0 ? -ListBalance : 0m;
    public string ListBalanceDisplay => ListCredit > 0.005m ? $"- ₹ {ListCredit:N2} Cr" : $"₹ {ListOutstanding:N2}";

    /// <summary>True once the account has any expense entry or settlement (server flag on the list).</summary>
    [JsonPropertyName("hasActivity")] public bool HasActivity { get; set; }

    /// <summary>Delete is offered only for accounts with no entries yet.</summary>
    public bool IsDeletable => !HasActivity;

    // Vendor credit reads as a NEGATIVE balance: they owe us, not the other way round.
    public string BalanceDisplay => HasCredit ? $"- ₹ {AdvanceBalance:N2} Cr" : $"₹ {CurrentOutstanding:N2}";
    public string BalanceColor => HasCredit ? "#1565C0" : (CurrentOutstanding > 0.005m ? "#C62828" : "#1B7A33");

    public string StatusLabel => HasCredit ? "Credit" : ExpenseEnums.AccountStatusLabel(Status);
    public string StatusColor => HasCredit ? "#1565C0" : ExpenseEnums.AccountStatusColor(Status);

    public string PhoneDisplay => string.IsNullOrWhiteSpace(Phone) ? "—" : Phone;
    public string ContactDisplay =>
        string.IsNullOrWhiteSpace(ContactPerson)
            ? PhoneDisplay
            : (string.IsNullOrWhiteSpace(Phone) ? ContactPerson : $"{ContactPerson} ({Phone})");
}

/// <summary>An account's Expense / Paid / Balance for the selected period (GET /expenses/accounts with a range).</summary>
public class AccountPeriodFigures
{
    /// <summary>Entries booked inside the period (opening balance excluded).</summary>
    [JsonPropertyName("expense")] public decimal Expense { get; set; }
    /// <summary>Payments made inside the period (refunds excluded).</summary>
    [JsonPropertyName("paid")] public decimal Paid { get; set; }
    /// <summary>Net owed at the period end; positive = we owe, negative = vendor credit.</summary>
    [JsonPropertyName("balance")] public decimal Balance { get; set; }
}

// ── Expense Entry (single occurrence) ─────────────────────────────────────────
public class ExpenseEntry
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("entryNo")] public string EntryNo { get; set; } = string.Empty;
    [JsonPropertyName("accountId")] public PopulatedRef? Account { get; set; }
    [JsonPropertyName("category")] public string Category { get; set; } = string.Empty;
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("paidAmount")] public decimal PaidAmount { get; set; }
    [JsonPropertyName("outstandingAmount")] public decimal OutstandingAmount { get; set; }
    [JsonPropertyName("status")] public string Status { get; set; } = "unpaid";
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] [JsonPropertyName("date")] public DateTime? Date { get; set; }
    [JsonPropertyName("description")] public string Description { get; set; } = string.Empty;
    [JsonPropertyName("isOpening")] public bool IsOpening { get; set; }

    public string DateDisplay => Date?.ToLocalTime().ToString("dd-MMM-yyyy") ?? "—";
    public string StatusLabel => ExpenseEnums.EntryStatusLabel(Status);
    public string StatusColor => ExpenseEnums.EntryStatusColor(Status);
    public string AccountName => Account?.Name ?? "—";

    /// <summary>An entry with any settlement applied is part of the books and can no longer be deleted.</summary>
    public bool CanDelete => PaidAmount <= 0;
}

// ── Expense Settlement (immutable payment) ────────────────────────────────────
public class ExpenseSettlement
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("settlementNo")] public string SettlementNo { get; set; } = string.Empty;
    [JsonPropertyName("accountId")] public PopulatedRef? Account { get; set; }
    [JsonPropertyName("type")] public string Type { get; set; } = string.Empty;
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] [JsonPropertyName("date")] public DateTime? Date { get; set; }
    [JsonPropertyName("reference")] public string Reference { get; set; } = string.Empty;
    [JsonPropertyName("note")] public string Note { get; set; } = string.Empty;
    [JsonPropertyName("saleInvoiceNo")] public string SaleInvoiceNo { get; set; } = string.Empty;
    [JsonPropertyName("chequeNo")] public string ChequeNo { get; set; } = string.Empty;
    [JsonPropertyName("bankName")] public string BankName { get; set; } = string.Empty;
    /// <summary>The Cash &amp; Bank account the money left from (or was deposited to for a refund).</summary>
    [JsonPropertyName("cashBankAccountId")] public SettlementAccountRef? CashBankAccount { get; set; }

    public string DateDisplay => Date?.ToLocalTime().ToString("dd-MMM-yyyy") ?? "—";
    public string AccountDisplay => CashBankAccount?.Display ?? (Type == ExpenseEnums.SettlementExchange ? "Goods (no money)" : "—");
    public string TypeLabel => ExpenseEnums.SettlementTypeLabel(Type);
    public string TypeColor => ExpenseEnums.SettlementTypeColor(Type);
    public string AccountName => Account?.Name ?? "—";

    // Best available human reference for the "Reference" column.
    public string ReferenceDisplay
    {
        get
        {
            if (Type == ExpenseEnums.SettlementExchange && !string.IsNullOrWhiteSpace(SaleInvoiceNo))
                return $"Invoice {SaleInvoiceNo}";
            if (Type == ExpenseEnums.SettlementCheque && !string.IsNullOrWhiteSpace(ChequeNo))
                return $"Cheque {ChequeNo}";
            return string.IsNullOrWhiteSpace(Reference) ? "—" : Reference;
        }
    }
}

/// <summary>Cash &amp; Bank account shown on a settlement record (name, type and bank details).</summary>
[JsonConverter(typeof(POS.Client.Helpers.SettlementAccountRefConverter))]
public class SettlementAccountRef
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("type")] public string Type { get; set; } = string.Empty;
    [JsonPropertyName("bankName")] public string BankName { get; set; } = string.Empty;
    [JsonPropertyName("accountNumber")] public string AccountNumber { get; set; } = string.Empty;

    /// <summary>"Cash in Hand · Cash" or "Central Bank Account ····L-01 · Bank".</summary>
    public string Display
    {
        get
        {
            var label = string.Equals(Type, "cash", StringComparison.OrdinalIgnoreCase) ? "Cash"
                : string.Equals(Type, "upi", StringComparison.OrdinalIgnoreCase) ? "UPI" : "Bank";
            var tail = AccountNumber.Length >= 4 ? $" ····{AccountNumber[^4..]}" : string.Empty;
            return string.IsNullOrWhiteSpace(Name) ? "—" : $"{Name}{tail} · {label}";
        }
    }
}

// ── Dashboard summary (GET /expenses/summary) ─────────────────────────────────
public class ExpenseStatusBucket
{
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
    [JsonPropertyName("count")] public int Count { get; set; }
    [JsonPropertyName("outstanding")] public decimal Outstanding { get; set; }
}

public class ExpenseSummary
{
    [JsonPropertyName("totalExpense")] public decimal TotalExpense { get; set; }
    [JsonPropertyName("totalPaid")] public decimal TotalPaid { get; set; }
    [JsonPropertyName("totalOutstanding")] public decimal TotalOutstanding { get; set; }
    [JsonPropertyName("accountCount")] public int AccountCount { get; set; }
    /// <summary>Vendor credit held across all accounts (they owe us).</summary>
    [JsonPropertyName("totalCredit")] public decimal TotalCredit { get; set; }
    [JsonPropertyName("byStatus")] public List<ExpenseStatusBucket> ByStatus { get; set; } = new();
    [JsonPropertyName("monthly")] public MonthlyExpenseStats Monthly { get; set; } = new();
}

public class MonthlyCategoryStat
{
    [JsonPropertyName("category")] public string Category { get; set; } = string.Empty;
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("due")] public decimal Due { get; set; }
    public string Display => $"{Category}  ₹ {Amount:N0}" + (Due > 0.005m ? $"  (due ₹ {Due:N0})" : string.Empty);
}

public class MonthlyPaidStat
{
    [JsonPropertyName("type")] public string Type { get; set; } = string.Empty;
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
}

/// <summary>One reporting period of expense activity (GET /expenses/summary → monthly).</summary>
public class MonthlyExpenseStats
{
    [JsonPropertyName("month")] public string Month { get; set; } = string.Empty;
    [JsonPropertyName("dateFrom")] public string? DateFrom { get; set; }
    [JsonPropertyName("dateTo")] public string? DateTo { get; set; }
    [JsonPropertyName("booked")] public decimal Booked { get; set; }
    [JsonPropertyName("dueFromMonth")] public decimal DueFromMonth { get; set; }
    [JsonPropertyName("entryCount")] public int EntryCount { get; set; }
    [JsonPropertyName("carriedForward")] public decimal CarriedForward { get; set; }
    [JsonPropertyName("paidInMonth")] public decimal PaidInMonth { get; set; }
    [JsonPropertyName("paidByType")] public List<MonthlyPaidStat> PaidByType { get; set; } = new();
    [JsonPropertyName("refundsInMonth")] public decimal RefundsInMonth { get; set; }
    [JsonPropertyName("topCategories")] public List<MonthlyCategoryStat> TopCategories { get; set; } = new();

    /// <summary>"Cash ₹ 500 · Exchange (Goods) ₹ 450" — how the period's payments were made.</summary>
    public string PaidBreakdown => PaidByType.Count == 0
        ? "No payments in this period"
        : string.Join(" · ", PaidByType.Select(p => $"{ExpenseEnums.SettlementTypeLabel(p.Type)} ₹ {p.Amount:N0}"));

    public string TopCategoriesDisplay => TopCategories.Count == 0
        ? "No expenses booked in this period"
        : string.Join("   |   ", TopCategories.Select(c => c.Display));
}


/// <summary>Sale invoice picked for an exchange settlement: total and the goods value still unsettled.</summary>
public class ExchangeInvoicePreview
{
    [JsonPropertyName("billNo")] public string BillNo { get; set; } = string.Empty;
    [JsonPropertyName("invoiceTotal")] public decimal InvoiceTotal { get; set; }
    [JsonPropertyName("alreadySettled")] public decimal AlreadySettled { get; set; }
    [JsonPropertyName("available")] public decimal Available { get; set; }
}
