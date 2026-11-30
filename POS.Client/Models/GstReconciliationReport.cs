using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>Severity values emitted by /reports/gst/reconciliation anomalies.</summary>
public static class GstReconSeverity
{
    public const string High = "high";
    public const string Medium = "medium";
    public const string Low = "low";
}

/// <summary>Calendar-day window the server actually reconciled (IST, inclusive).</summary>
public class GstReconPeriod
{
    [JsonPropertyName("from")] public string From { get; set; } = string.Empty;
    [JsonPropertyName("to")] public string To { get; set; } = string.Empty;
}

/// <summary>One side of the reconciliation: outward (sales) or inward (purchases / ITC).</summary>
public class GstReconSide
{
    [JsonPropertyName("taxableValue")] public decimal TaxableValue { get; set; }
    [JsonPropertyName("cgst")] public decimal Cgst { get; set; }
    [JsonPropertyName("sgst")] public decimal Sgst { get; set; }
    [JsonPropertyName("igst")] public decimal Igst { get; set; }
    [JsonPropertyName("cess")] public decimal Cess { get; set; }
    /// <summary>Total tax (cgst + sgst + igst + cess).</summary>
    [JsonPropertyName("total")] public decimal Total { get; set; }
    [JsonPropertyName("invoiceCount")] public int InvoiceCount { get; set; }
}

/// <summary>Outward minus inward tax per head; negative total = ITC carry-forward.</summary>
public class GstReconNetPayable
{
    [JsonPropertyName("cgst")] public decimal Cgst { get; set; }
    [JsonPropertyName("sgst")] public decimal Sgst { get; set; }
    [JsonPropertyName("igst")] public decimal Igst { get; set; }
    [JsonPropertyName("cess")] public decimal Cess { get; set; }
    [JsonPropertyName("total")] public decimal Total { get; set; }
}

/// <summary>One GST-rate row of the rate-wise grid.</summary>
public class GstReconRateRow
{
    [JsonPropertyName("ratePercent")] public decimal RatePercent { get; set; }
    [JsonPropertyName("outwardTaxable")] public decimal OutwardTaxable { get; set; }
    [JsonPropertyName("outwardTax")] public decimal OutwardTax { get; set; }
    [JsonPropertyName("inwardTaxable")] public decimal InwardTaxable { get; set; }
    [JsonPropertyName("inwardTax")] public decimal InwardTax { get; set; }
}

/// <summary>A data-quality finding (missing GSTIN, tax mismatch, ...) with sample document numbers.</summary>
public class GstReconAnomaly
{
    [JsonPropertyName("code")] public string Code { get; set; } = string.Empty;
    /// <summary>high | medium | low (see <see cref="GstReconSeverity"/>).</summary>
    [JsonPropertyName("severity")] public string Severity { get; set; } = GstReconSeverity.Low;
    [JsonPropertyName("count")] public int Count { get; set; }
    [JsonPropertyName("label")] public string Label { get; set; } = string.Empty;
    [JsonPropertyName("sampleRefs")] public List<string> SampleRefs { get; set; } = new();

    [JsonIgnore] public string SeverityText => Severity?.ToUpperInvariant() ?? string.Empty;
    [JsonIgnore] public string SampleRefsText => string.Join(", ", SampleRefs ?? new List<string>());
}

/// <summary>Response of GET /reports/gst/reconciliation.</summary>
public class GstReconciliationReport
{
    [JsonPropertyName("period")] public GstReconPeriod Period { get; set; } = new();
    [JsonPropertyName("outward")] public GstReconSide Outward { get; set; } = new();
    [JsonPropertyName("inward")] public GstReconSide Inward { get; set; } = new();
    [JsonPropertyName("netPayable")] public GstReconNetPayable NetPayable { get; set; } = new();
    [JsonPropertyName("byRate")] public List<GstReconRateRow> ByRate { get; set; } = new();
    [JsonPropertyName("anomalies")] public List<GstReconAnomaly> Anomalies { get; set; } = new();
}

/// <summary>Display tile for the summary strip (built in the view model).</summary>
public class GstReconTile
{
    public string Title { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Detail { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
    /// <summary>True for the Net Payable tile — drives the highlighted style.</summary>
    public bool IsHighlight { get; set; }
}
