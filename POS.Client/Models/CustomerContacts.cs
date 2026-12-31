using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Helpers;
using POS.Client.Services.Export;

namespace POS.Client.Models;

/// <summary>
/// One distinct customer mobile in GET /reports/customer-contacts. An older server sends only the mobile, the last
/// sale date and the bill count: the rest stays empty and is shown as a dash.
/// </summary>
public partial class CustomerContactRow : ObservableObject
{
    private const string Unknown = "-";

    [JsonPropertyName("mobile")] public string Mobile { get; set; } = string.Empty;

    [JsonPropertyName("lastSaleAt")]
    [JsonConverter(typeof(UtcToLocalNullableDateTimeConverter))]
    public DateTime? LastSaleAt { get; set; }

    [JsonPropertyName("billCount")] public int BillCount { get; set; }
    [JsonPropertyName("name")] public string? Name { get; set; }
    [JsonPropertyName("customerId")] public string? CustomerId { get; set; }
    [JsonPropertyName("totalAmount")] public decimal? TotalAmount { get; set; }

    [JsonPropertyName("firstSaleAt")]
    [JsonConverter(typeof(UtcToLocalNullableDateTimeConverter))]
    public DateTime? FirstSaleAt { get; set; }

    [JsonPropertyName("lastBillNo")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? LastBillNo { get; set; }

    [JsonPropertyName("lastBillUrl")] public string? LastBillUrl { get; set; }
    [JsonPropertyName("storeName")] public string? StoreName { get; set; }
    [JsonPropertyName("due")] public decimal? Due { get; set; }
    [JsonPropertyName("inactive")] public bool Inactive { get; set; }

    /// <summary>1-based position across all pages (the grid's # column); set by the view model.</summary>
    [JsonIgnore] public int RowNumber { get; set; }

    [ObservableProperty] [property: JsonIgnore] private bool _isSelected;

    [JsonIgnore] public string NameText => string.IsNullOrWhiteSpace(Name) ? Unknown : Name.Trim();
    [JsonIgnore] public string BillNoText => string.IsNullOrWhiteSpace(LastBillNo) ? Unknown : LastBillNo;
    [JsonIgnore] public string LastDateText => LastSaleAt is { } d ? ExportFormatting.FormatDate(d) : string.Empty;
    [JsonIgnore] public string TotalText => TotalAmount is { } t ? SessionMoney.Compact(t) : SessionMoney.Blank;
    [JsonIgnore] public string DueText => HasDue ? SessionMoney.Compact(Due!.Value) : SessionMoney.Blank;
    [JsonIgnore] public bool HasDue => Due is > 0;
    [JsonIgnore] public string StoreText => string.IsNullOrWhiteSpace(StoreName) ? Unknown : StoreName;
    [JsonIgnore] public bool HasCustomer => !string.IsNullOrWhiteSpace(CustomerId);

    public MessageRecipient ToRecipient() => new()
    {
        CustomerId = CustomerId ?? string.Empty,
        Name = Name?.Trim() ?? string.Empty,
        Mobile = Mobile,
        Due = Due,
        LastBillNo = LastBillNo ?? string.Empty,
        LastBillDate = LastSaleAt,
        BillLink = LastBillUrl ?? string.Empty,
        StoreName = StoreName ?? string.Empty,
    };
}

/// <summary>Figures of the whole period and scope, before segment / search / paging.</summary>
public class CustomerContactsSummary
{
    [JsonPropertyName("contacts")] public int Contacts { get; set; }
    [JsonPropertyName("repeat")] public int Repeat { get; set; }
    [JsonPropertyName("inactive")] public int Inactive { get; set; }
    [JsonPropertyName("due")] public decimal Due { get; set; }
    [JsonPropertyName("dueCount")] public int? DueCount { get; set; }
    [JsonPropertyName("totalAmount")] public decimal TotalAmount { get; set; }
    [JsonPropertyName("walkInBills")] public int WalkInBills { get; set; }
}

/// <summary>One page of distinct customer mobiles.</summary>
public class CustomerContactsResult
{
    [JsonPropertyName("rows")] public List<CustomerContactRow> Rows { get; set; } = new();
    [JsonPropertyName("total")] public int Total { get; set; }
    [JsonPropertyName("page")] public int Page { get; set; } = 1;
    [JsonPropertyName("limit")] public int Limit { get; set; }
    [JsonPropertyName("totalPages")] public int TotalPages { get; set; } = 1;

    /// <summary>Null from a server that has no names, segments or sorting yet.</summary>
    [JsonPropertyName("summary")] public CustomerContactsSummary? Summary { get; set; }
}
