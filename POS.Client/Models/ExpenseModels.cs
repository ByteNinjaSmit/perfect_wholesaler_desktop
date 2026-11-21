using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using POS.Client.Constants;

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

    public string StatusLabel => ExpenseEnums.AccountStatusLabel(Status);
    public string StatusColor => ExpenseEnums.AccountStatusColor(Status);

    public string PhoneDisplay => string.IsNullOrWhiteSpace(Phone) ? "—" : Phone;
    public string ContactDisplay =>
        string.IsNullOrWhiteSpace(ContactPerson)
            ? PhoneDisplay
            : (string.IsNullOrWhiteSpace(Phone) ? ContactPerson : $"{ContactPerson} ({Phone})");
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

    public string DateDisplay => Date?.ToLocalTime().ToString("dd-MMM-yyyy") ?? "—";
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
    [JsonPropertyName("byStatus")] public List<ExpenseStatusBucket> ByStatus { get; set; } = new();
}
