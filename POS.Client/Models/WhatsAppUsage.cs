using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>
/// Outbound WhatsApp usage + derived spend, returned by
/// <c>GET /whatsapp/usage/summary</c>.
///
/// The ERP is send-only and sends exactly one template — the sale receipt.
/// Meta bills <b>per conversation</b> (a 24-hour session window), not per
/// message, and the ERP gets no billing feed, so <see cref="Spend"/> is an
/// estimate: delivered receipts are collapsed into (customer, 24-hour window)
/// conversations and each is priced at the fixed India UTILITY conversation
/// rate. Scope-aware; store scope is enforced server-side from the token.
/// </summary>
public class WhatsAppUsageSummary
{
    [JsonPropertyName("range")] public ProfitRange? Range { get; set; }
    [JsonPropertyName("scope")] public string Scope { get; set; } = string.Empty;
    [JsonPropertyName("integration")] public WhatsAppIntegrationStatus Integration { get; set; } = new();
    [JsonPropertyName("templates")] public List<WhatsAppTemplateDoc> Templates { get; set; } = new();
    [JsonPropertyName("dispatchStatuses")] public List<WhatsAppDispatchStatusDoc> DispatchStatuses { get; set; } = new();
    [JsonPropertyName("rateCard")] public WhatsAppRateCard RateCard { get; set; } = new();
    [JsonPropertyName("counts")] public WhatsAppReceiptCounts Counts { get; set; } = new();
    [JsonPropertyName("conversations")] public WhatsAppConversationCounts Conversations { get; set; } = new();
    [JsonPropertyName("skipReasons")] public List<WhatsAppSkipReasonCount> SkipReasons { get; set; } = new();
    [JsonPropertyName("spend")] public WhatsAppSpend Spend { get; set; } = new();
}

/// <summary>Whether the send path is switched on and fully credentialed.</summary>
public class WhatsAppIntegrationStatus
{
    [JsonPropertyName("enabled")] public bool Enabled { get; set; }
    [JsonPropertyName("configured")] public bool Configured { get; set; }
    [JsonPropertyName("templateName")] public string TemplateName { get; set; } = string.Empty;
    [JsonPropertyName("templateLanguage")] public string TemplateLanguage { get; set; } = string.Empty;

    /// <summary>Human-readable state for the status banner.</summary>
    public string Headline =>
        Enabled ? "Active — receipts are being sent"
        : Configured ? "Configured but switched off"
        : "Not configured — no receipts are sent";

    public bool IsActive => Enabled;
}

/// <summary>One priced line of the fixed India rate card.</summary>
public class WhatsAppRateLine
{
    [JsonPropertyName("category")] public string Category { get; set; } = string.Empty;
    [JsonPropertyName("ratePerConversationInr")] public decimal RatePerConversationInr { get; set; }
}

public class WhatsAppRateCard
{
    [JsonPropertyName("currency")] public string Currency { get; set; } = "INR";
    [JsonPropertyName("region")] public string Region { get; set; } = string.Empty;
    [JsonPropertyName("pricingModel")] public string PricingModel { get; set; } = string.Empty;
    [JsonPropertyName("effectiveFrom")] public string EffectiveFrom { get; set; } = string.Empty;
    [JsonPropertyName("source")] public string Source { get; set; } = string.Empty;
    [JsonPropertyName("note")] public string Note { get; set; } = string.Empty;
    [JsonPropertyName("conversationWindowHours")] public int ConversationWindowHours { get; set; } = 24;
    [JsonPropertyName("freeTierConversationsPerMonth")] public int FreeTierConversationsPerMonth { get; set; }
    [JsonPropertyName("lines")] public List<WhatsAppRateLine> Lines { get; set; } = new();
}

/// <summary>Receipt delivery-status counts for the selected scope + range.</summary>
public class WhatsAppReceiptCounts
{
    [JsonPropertyName("sent")] public int Sent { get; set; }
    [JsonPropertyName("pending")] public int Pending { get; set; }
    [JsonPropertyName("failed")] public int Failed { get; set; }
    [JsonPropertyName("skipped")] public int Skipped { get; set; }
    [JsonPropertyName("attempted")] public int Attempted { get; set; }
    [JsonPropertyName("totalBills")] public int TotalBills { get; set; }

    /// <summary>Share of confirmed invoices that actually got a receipt (0–100).</summary>
    public double DeliveryRatePercent => TotalBills == 0 ? 0 : System.Math.Round(100.0 * Sent / TotalBills, 1);
}

/// <summary>Sent receipts collapsed into billable 24-hour conversation windows.</summary>
public class WhatsAppConversationCounts
{
    [JsonPropertyName("billable")] public int Billable { get; set; }
    [JsonPropertyName("projected")] public int Projected { get; set; }
    [JsonPropertyName("customers")] public int Customers { get; set; }
    [JsonPropertyName("conversationsPerCustomer")] public decimal ConversationsPerCustomer { get; set; }
    [JsonPropertyName("messagesPerConversation")] public decimal MessagesPerConversation { get; set; }
}

/// <summary>A skip reason and how many bills carry it.</summary>
public class WhatsAppSkipReasonCount
{
    [JsonPropertyName("reason")] public string Reason { get; set; } = string.Empty;
    [JsonPropertyName("count")] public int Count { get; set; }
}

/// <summary>Derived spend for the range — conversation-based.</summary>
public class WhatsAppSpend
{
    [JsonPropertyName("category")] public string Category { get; set; } = string.Empty;
    [JsonPropertyName("pricingModel")] public string PricingModel { get; set; } = string.Empty;
    [JsonPropertyName("ratePerConversationInr")] public decimal RatePerConversationInr { get; set; }
    [JsonPropertyName("billableConversations")] public int BillableConversations { get; set; }
    [JsonPropertyName("spentInr")] public decimal SpentInr { get; set; }
    [JsonPropertyName("projectedInr")] public decimal ProjectedInr { get; set; }

    /// <summary>What a naive per-message reading would have shown (sent × rate).</summary>
    [JsonPropertyName("ifPricedPerMessageInr")] public decimal IfPricedPerMessageInr { get; set; }

    /// <summary>Amount conversation batching saved vs. a per-message reading.</summary>
    public decimal ConversationSavingInr => System.Math.Max(0m, IfPricedPerMessageInr - SpentInr);
}

// ── Catalogue (static template documentation from the server) ───────────────────

/// <summary>One positional body placeholder of a template.</summary>
public class WhatsAppTemplateParamDoc
{
    [JsonPropertyName("position")] public int Position { get; set; }
    [JsonPropertyName("label")] public string Label { get; set; } = string.Empty;
    [JsonPropertyName("source")] public string Source { get; set; } = string.Empty;

    public string Placeholder => "{{" + Position + "}}";
}

/// <summary>One eligibility rule that must hold for a receipt to be sent.</summary>
public class WhatsAppEligibilityRuleDoc
{
    [JsonPropertyName("rule")] public string Rule { get; set; } = string.Empty;
    [JsonPropertyName("detail")] public string Detail { get; set; } = string.Empty;
}

/// <summary>Full description of one ERP-sent template.</summary>
public class WhatsAppTemplateDoc
{
    [JsonPropertyName("key")] public string Key { get; set; } = string.Empty;
    [JsonPropertyName("title")] public string Title { get; set; } = string.Empty;
    [JsonPropertyName("category")] public string Category { get; set; } = string.Empty;
    [JsonPropertyName("purpose")] public string Purpose { get; set; } = string.Empty;
    [JsonPropertyName("trigger")] public string Trigger { get; set; } = string.Empty;
    [JsonPropertyName("scope")] public string Scope { get; set; } = string.Empty;
    [JsonPropertyName("recipient")] public string Recipient { get; set; } = string.Empty;
    [JsonPropertyName("header")] public string Header { get; set; } = string.Empty;
    [JsonPropertyName("button")] public string Button { get; set; } = string.Empty;
    [JsonPropertyName("params")] public List<WhatsAppTemplateParamDoc> Params { get; set; } = new();
    [JsonPropertyName("eligibility")] public List<WhatsAppEligibilityRuleDoc> Eligibility { get; set; } = new();
    [JsonPropertyName("delivery")] public string Delivery { get; set; } = string.Empty;
}

/// <summary>Meaning of one <c>receiptWhatsApp.status</c> value.</summary>
public class WhatsAppDispatchStatusDoc
{
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
    [JsonPropertyName("meaning")] public string Meaning { get; set; } = string.Empty;
    [JsonPropertyName("billable")] public bool Billable { get; set; }

    public string BillableLabel => Billable ? "Billable" : "Free";
}
