using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>
/// Outbound WhatsApp usage + derived spend, returned by
/// <c>GET /whatsapp/usage/summary</c>.
///
/// The ERP is send-only. It gets no billing feed from Meta, so cost is derived
/// per message: every message Meta accepted ("sent") is priced at its template
/// category's fixed India per-message rate. Scope-aware (warehouse / store /
/// franchise / all-stores / company); store scope is enforced server-side.
///
/// <see cref="Totals"/>, <see cref="Daily"/> and <see cref="ByTemplate"/> cover
/// EVERY ERP template; <see cref="Totals"/> equals the sum of <see cref="Daily"/>.
/// <see cref="Counts"/>, <see cref="SkipReasons"/> and <see cref="Spend"/> are the
/// sale receipt alone.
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
    [JsonPropertyName("skipReasons")] public List<WhatsAppSkipReasonCount> SkipReasons { get; set; } = new();
    [JsonPropertyName("spend")] public WhatsAppSpend Spend { get; set; } = new();
    [JsonPropertyName("totals")] public WhatsAppUsageTotals Totals { get; set; } = new();
    [JsonPropertyName("daily")] public List<WhatsAppDailyRow> Daily { get; set; } = new();
    [JsonPropertyName("byTemplate")] public List<WhatsAppTemplateTotals> ByTemplate { get; set; } = new();
}

// ── Every ERP template: status tallies + derived cost ─────────────────────────────

/// <summary>Message counts by status with the derived cost (sent × rate).</summary>
public class WhatsAppStatusTally
{
    [JsonPropertyName("sent")] public int Sent { get; set; }
    [JsonPropertyName("pending")] public int Pending { get; set; }
    [JsonPropertyName("failed")] public int Failed { get; set; }
    [JsonPropertyName("skipped")] public int Skipped { get; set; }
    [JsonPropertyName("total")] public int Total { get; set; }
    [JsonPropertyName("cost")] public decimal Cost { get; set; }
}

/// <summary>One IST day of the usage breakdown.</summary>
public class WhatsAppDailyRow : WhatsAppStatusTally
{
    /// <summary>YYYY-MM-DD (IST).</summary>
    [JsonPropertyName("date")] public string Date { get; set; } = string.Empty;

    public DateTime? Day => DateTime.TryParseExact(Date, "yyyy-MM-dd", CultureInfo.InvariantCulture,
        DateTimeStyles.None, out var d) ? d : null;

    public string DayLabel => Day?.ToString("dd/MM/yyyy ddd", CultureInfo.InvariantCulture) ?? Date;

    /// <summary>True on the synthetic "Total" row appended under the day-wise table.</summary>
    [JsonIgnore] public bool IsTotalRow { get; init; }

    /// <summary>A total row carrying the KPI totals (which equal the sum of the days).</summary>
    public static WhatsAppDailyRow TotalOf(WhatsAppStatusTally t, string label) => new()
    {
        Date = label,
        Sent = t.Sent,
        Pending = t.Pending,
        Failed = t.Failed,
        Skipped = t.Skipped,
        Total = t.Total,
        Cost = t.Cost,
        IsTotalRow = true,
    };
}

/// <summary>KPI totals for the filter (the column sums of the day rows).</summary>
public class WhatsAppUsageTotals : WhatsAppStatusTally
{
    /// <summary>sent + pending + failed.</summary>
    [JsonPropertyName("attempted")] public int Attempted { get; set; }

    /// <summary>Share of attempted messages Meta accepted (0–100).</summary>
    public double SendSuccessPercent => Attempted == 0 ? 0 : System.Math.Round(100.0 * Sent / Attempted, 1);
}

/// <summary>One template's totals for the filter.</summary>
public class WhatsAppTemplateTotals : WhatsAppStatusTally
{
    [JsonPropertyName("type")] public string Type { get; set; } = string.Empty;
    [JsonPropertyName("title")] public string Title { get; set; } = string.Empty;
    [JsonPropertyName("templateName")] public string TemplateName { get; set; } = string.Empty;
    [JsonPropertyName("category")] public string Category { get; set; } = string.Empty;
    [JsonPropertyName("ratePerMessageInr")] public decimal RatePerMessageInr { get; set; }
}

/// <summary>One row of <c>GET /whatsapp/usage/messages</c>.</summary>
public class WhatsAppMessageRow
{
    [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
    /// <summary>ISO time it was sent (or last attempted / recorded).</summary>
    [JsonPropertyName("at")] public string? At { get; set; }
    [JsonPropertyName("type")] public string Type { get; set; } = string.Empty;
    [JsonPropertyName("title")] public string Title { get; set; } = string.Empty;
    [JsonPropertyName("templateName")] public string TemplateName { get; set; } = string.Empty;
    [JsonPropertyName("category")] public string Category { get; set; } = string.Empty;
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
    [JsonPropertyName("recipientName")] public string RecipientName { get; set; } = string.Empty;
    [JsonPropertyName("mobile")] public string Mobile { get; set; } = string.Empty;
    [JsonPropertyName("refType")] public string RefType { get; set; } = string.Empty;
    [JsonPropertyName("refNo")] public string RefNo { get; set; } = string.Empty;
    [JsonPropertyName("storeId")] public string? StoreId { get; set; }
    [JsonPropertyName("storeName")] public string StoreName { get; set; } = string.Empty;
    [JsonPropertyName("error")] public string Error { get; set; } = string.Empty;
    [JsonPropertyName("reason")] public string Reason { get; set; } = string.Empty;
    [JsonPropertyName("attempts")] public int Attempts { get; set; }
    [JsonPropertyName("cost")] public decimal Cost { get; set; }

    /// <summary>The message time in the PC's local zone (null when the server sent none).</summary>
    public DateTime? AtLocal => DateTimeOffset.TryParse(At, CultureInfo.InvariantCulture,
        DateTimeStyles.AssumeUniversal, out var t) ? t.LocalDateTime : null;

    public string StatusLabel => POS.Client.Constants.WhatsAppUsageConstants.StatusLabel(Status);

    /// <summary>Raw failure text when it adds detail to the friendly reason (tooltip).</summary>
    public string ReasonDetail => string.IsNullOrWhiteSpace(Error) || Error == Reason ? Reason : $"{Reason}\n({Error})";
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
        Enabled ? "Active — WhatsApp messages are being sent"
        : Configured ? "Configured but switched off — attempts are recorded as dry runs"
        : "Not configured — no WhatsApp messages are sent";

    public bool IsActive => Enabled;
}

/// <summary>One priced line of the fixed India rate card.</summary>
public class WhatsAppRateLine
{
    [JsonPropertyName("category")] public string Category { get; set; } = string.Empty;
    [JsonPropertyName("ratePerMessageInr")] public decimal RatePerMessageInr { get; set; }
}

public class WhatsAppRateCard
{
    [JsonPropertyName("currency")] public string Currency { get; set; } = "INR";
    [JsonPropertyName("region")] public string Region { get; set; } = string.Empty;
    [JsonPropertyName("effectiveFrom")] public string EffectiveFrom { get; set; } = string.Empty;
    [JsonPropertyName("source")] public string Source { get; set; } = string.Empty;
    [JsonPropertyName("note")] public string Note { get; set; } = string.Empty;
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

/// <summary>A skip reason and how many bills carry it.</summary>
public class WhatsAppSkipReasonCount
{
    [JsonPropertyName("reason")] public string Reason { get; set; } = string.Empty;
    [JsonPropertyName("count")] public int Count { get; set; }
}

/// <summary>Derived spend for the range.</summary>
public class WhatsAppSpend
{
    [JsonPropertyName("category")] public string Category { get; set; } = string.Empty;
    [JsonPropertyName("ratePerMessageInr")] public decimal RatePerMessageInr { get; set; }
    [JsonPropertyName("billableMessages")] public int BillableMessages { get; set; }
    [JsonPropertyName("spentInr")] public decimal SpentInr { get; set; }
    [JsonPropertyName("projectedInr")] public decimal ProjectedInr { get; set; }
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
    [JsonPropertyName("messageType")] public string MessageType { get; set; } = string.Empty;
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

/// <summary>Meaning of one unified message status value.</summary>
public class WhatsAppDispatchStatusDoc
{
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
    [JsonPropertyName("meaning")] public string Meaning { get; set; } = string.Empty;
    [JsonPropertyName("billable")] public bool Billable { get; set; }

    public string BillableLabel => Billable ? "Billed" : "Free";
}
