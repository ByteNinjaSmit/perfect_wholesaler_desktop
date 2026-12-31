using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Services.Export;

namespace POS.Client.Models;

public sealed class StaffMoneyPerson
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("staffCode")] public string StaffCode { get; set; } = string.Empty;
}

/// <summary>One money movement between the business and a staff member (GET staff/money).</summary>
public sealed class StaffMoneyRow : ObservableObject
{
    [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("date")] public string? Date { get; set; }
    [JsonPropertyName("kind")] public string Kind { get; set; } = string.Empty;
    [JsonPropertyName("staff")] public StaffMoneyPerson Staff { get; set; } = new();
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("direction")] public string Direction { get; set; } = string.Empty;
    [JsonPropertyName("method")] public string? Method { get; set; }
    [JsonPropertyName("accountName")] public string? AccountName { get; set; }
    [JsonPropertyName("reference")] public string? Reference { get; set; }
    [JsonPropertyName("note")] public string? Note { get; set; }
    [JsonPropertyName("byName")] public string? ByName { get; set; }
    [JsonPropertyName("sourceId")] public string? SourceId { get; set; }
    /// <summary>Still to come back on an advance; null for other kinds.</summary>
    [JsonPropertyName("open")] public decimal? Open { get; set; }

    [JsonIgnore] public string DateLabel => StaffDates.InstantDate(Date);
    [JsonIgnore]
    public string DateLine => string.Join(" · ", new[] { DateLabel, ViaLabel }.Where(s => !string.IsNullOrWhiteSpace(s)));
    [JsonIgnore] public string ByLabel => string.IsNullOrWhiteSpace(ByName) ? string.Empty : $"by {ByName}";
    [JsonIgnore] public string KindLabel => StaffMoneyConstants.KindLabel(Kind);
    [JsonIgnore] public bool IsIn => Direction == StaffMoneyConstants.DirectionIn;
    [JsonIgnore] public bool IsOut => Direction == StaffMoneyConstants.DirectionOut;
    [JsonIgnore]
    public string AmountLabel => (IsIn ? "+ " : IsOut ? "− " : string.Empty) + ExportFormatting.FormatInr(Amount);
    [JsonIgnore]
    public string OpenLabel => Open is > 0 ? $"{ExportFormatting.FormatInr(Open.Value)} still to return" : string.Empty;
    /// <summary>The account the money moved through, else how it was settled.</summary>
    [JsonIgnore]
    public string ViaLabel => string.IsNullOrWhiteSpace(AccountName)
        ? StaffMoneyConstants.MethodLabel(Method ?? string.Empty)
        : AccountName!;
    [JsonIgnore]
    public string NoteLine => string.Join(" · ",
        new[] { Note, Reference }.Where(s => !string.IsNullOrWhiteSpace(s)));

    // ── Row actions: what the row allows AND the user's rights ──
    [JsonIgnore] public bool ShowReceiveBack { get; private set; }
    [JsonIgnore] public bool ShowSlip { get; private set; }

    public StaffMoneyRow ApplyRights(bool canReceive, bool canPrintSlip)
    {
        ShowReceiveBack = canReceive && Kind == StaffMoneyConstants.AdvanceGiven && Open is > 0;
        ShowSlip = canPrintSlip && Kind == StaffMoneyConstants.SalaryPaid && !string.IsNullOrEmpty(SourceId);
        return this;
    }
}

/// <summary>Totals per kind for the filter; null when the user may not see that kind.</summary>
public sealed class StaffMoneyTotals
{
    [JsonPropertyName("salaryPaid")] public decimal? SalaryPaid { get; set; }
    [JsonPropertyName("advanceGiven")] public decimal? AdvanceGiven { get; set; }
    [JsonPropertyName("advanceReturned")] public decimal? AdvanceReturned { get; set; }
    [JsonPropertyName("advanceCut")] public decimal? AdvanceCut { get; set; }
    [JsonPropertyName("bonus")] public decimal? Bonus { get; set; }
    [JsonPropertyName("goods")] public decimal? Goods { get; set; }

    public decimal? For(string kind) => kind switch
    {
        StaffMoneyConstants.SalaryPaid => SalaryPaid,
        StaffMoneyConstants.AdvanceGiven => AdvanceGiven,
        StaffMoneyConstants.AdvanceReturned => AdvanceReturned,
        StaffMoneyConstants.AdvanceCut => AdvanceCut,
        StaffMoneyConstants.Bonus => Bonus,
        StaffMoneyConstants.Goods => Goods,
        _ => null,
    };

    /// <summary>Totals of rows filtered on this PC (the search box), by the server's rule.</summary>
    public static StaffMoneyTotals Of(IEnumerable<StaffMoneyRow> rows)
    {
        var sums = rows.Where(r => r.Method != StaffMoneyConstants.MethodOpening)
            .GroupBy(r => r.Kind).ToDictionary(g => g.Key, g => g.Sum(r => r.Amount));
        decimal Sum(string kind) => sums.GetValueOrDefault(kind);
        return new StaffMoneyTotals
        {
            SalaryPaid = Sum(StaffMoneyConstants.SalaryPaid),
            AdvanceGiven = Sum(StaffMoneyConstants.AdvanceGiven),
            AdvanceReturned = Sum(StaffMoneyConstants.AdvanceReturned),
            AdvanceCut = Sum(StaffMoneyConstants.AdvanceCut),
            Bonus = Sum(StaffMoneyConstants.Bonus),
            Goods = Sum(StaffMoneyConstants.Goods),
        };
    }
}

public sealed class StaffMoneyPage
{
    [JsonPropertyName("rows")] public List<StaffMoneyRow> Rows { get; set; } = new();
    [JsonPropertyName("totals")] public StaffMoneyTotals Totals { get; set; } = new();
    [JsonPropertyName("page")] public int Page { get; set; }
    [JsonPropertyName("limit")] public int Limit { get; set; }
    [JsonPropertyName("total")] public int Total { get; set; }
    [JsonPropertyName("totalPages")] public int TotalPages { get; set; }
}

/// <summary>Filter of GET staff/money.</summary>
public sealed record StaffMoneyQuery(DateTime From, DateTime To, string? StaffId = null, string? Kind = null,
    string? StoreId = null);
