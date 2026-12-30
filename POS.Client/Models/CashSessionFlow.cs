using System.Text.Json.Serialization;
using POS.Client.Helpers;

namespace POS.Client.Models;

// ── GET /cash-sessions/:id/flow ─────────────────────────────────────────────

/// <summary>Every rupee of one cash session: totals, grouped amounts, lines and the money checks.</summary>
public class CashSessionFlow
{
    [JsonPropertyName("session")] public CashSession? Session { get; set; }
    [JsonPropertyName("linkedAccount")] public LinkedAccount? LinkedAccount { get; set; }
    [JsonPropertyName("totals")] public FlowTotals Totals { get; set; } = new();
    [JsonPropertyName("groups")] public List<FlowGroup> Groups { get; set; } = new();
    [JsonPropertyName("lines")] public List<FlowLine> Lines { get; set; } = new();
    /// <summary>False for an older session that has no linked cash account.</summary>
    [JsonPropertyName("linesAvailable")] public bool LinesAvailable { get; set; } = true;
    [JsonPropertyName("truncated")] public bool Truncated { get; set; }
    [JsonPropertyName("checks")] public List<FlowCheck> Checks { get; set; } = new();
}

public class FlowTotals
{
    [JsonPropertyName("opening")] public decimal? Opening { get; set; }
    [JsonPropertyName("cashIn")] public decimal? CashIn { get; set; }
    [JsonPropertyName("cashOut")] public decimal? CashOut { get; set; }
    [JsonPropertyName("expected")] public decimal? Expected { get; set; }
    /// <summary>Null while the session is open.</summary>
    [JsonPropertyName("counted")] public decimal? Counted { get; set; }
    [JsonPropertyName("difference")] public decimal? Difference { get; set; }
    /// <summary>Null once the session is closed.</summary>
    [JsonPropertyName("bookBalance")] public decimal? BookBalance { get; set; }
}

public class FlowGroup
{
    [JsonPropertyName("key")] public string Key { get; set; } = string.Empty;
    [JsonPropertyName("label")] public string Label { get; set; } = string.Empty;
    [JsonPropertyName("direction")] public string Direction { get; set; } = string.Empty;
    [JsonPropertyName("count")] public int Count { get; set; }
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
}

public class FlowLine
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonConverter(typeof(UtcToLocalNullableDateTimeConverter))]
    [JsonPropertyName("at")] public DateTime? At { get; set; }
    [JsonPropertyName("source")] public string Source { get; set; } = string.Empty;
    [JsonPropertyName("typeLabel")] public string? TypeLabel { get; set; }
    [JsonPropertyName("txnNo")] public string? TxnNo { get; set; }
    [JsonPropertyName("party")] public string? Party { get; set; }
    [JsonPropertyName("note")] public string? Note { get; set; }
    [JsonPropertyName("received")] public decimal Received { get; set; }
    [JsonPropertyName("paid")] public decimal Paid { get; set; }
    [JsonPropertyName("running")] public decimal? Running { get; set; }
    [JsonPropertyName("isCorrection")] public bool IsCorrection { get; set; }
    [JsonPropertyName("superseded")] public bool Superseded { get; set; }
    [JsonConverter(typeof(UserRefConverter))]
    [JsonPropertyName("createdBy")] public UserRef? CreatedBy { get; set; }

    public string CreatedByName => UserText.Of(CreatedBy);
}

public class FlowCheck
{
    public const string WarnLevel = "warn";

    [JsonPropertyName("code")] public string Code { get; set; } = string.Empty;
    [JsonPropertyName("level")] public string Level { get; set; } = string.Empty;
    [JsonPropertyName("title")] public string Title { get; set; } = string.Empty;
    [JsonPropertyName("detail")] public string? Detail { get; set; }
    [JsonPropertyName("amount")] public decimal? Amount { get; set; }
    [JsonPropertyName("items")] public List<FlowCheckItem> Items { get; set; } = new();

    public bool IsWarning => string.Equals(Level, WarnLevel, StringComparison.OrdinalIgnoreCase);
}

public class FlowCheckItem
{
    [JsonPropertyName("refNo")] public string? RefNo { get; set; }
    [JsonPropertyName("party")] public string? Party { get; set; }
    [JsonPropertyName("amount")] public decimal? Amount { get; set; }
    [JsonConverter(typeof(UtcToLocalNullableDateTimeConverter))]
    [JsonPropertyName("at")] public DateTime? At { get; set; }
}
