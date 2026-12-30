using System.Text.Json.Serialization;
using POS.Client.Constants;
using POS.Client.Helpers;

namespace POS.Client.Models;

public class SaleRefundItemRecord
{
    [JsonPropertyName("productName")] public string ProductName { get; set; } = string.Empty;
    [JsonPropertyName("unit")] public string Unit { get; set; } = string.Empty;
    [JsonPropertyName("qty")] public decimal Qty { get; set; }
    [JsonPropertyName("rate")] public decimal Rate { get; set; }
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("reasonCode")] public string ReasonCode { get; set; } = string.Empty;
    [JsonPropertyName("disposition")] public string Disposition { get; set; } = string.Empty;
}

public class SaleRefundPaymentRecord
{
    [JsonPropertyName("method")] public string Method { get; set; } = string.Empty;
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    /// <summary>Plain id on the list; { _id, name } on the details call.</summary>
    [JsonPropertyName("accountId")] public PopulatedRef? Account { get; set; }
}

/// <summary>A refund of goods that have no bill (<c>GET /returns/refunds</c>).</summary>
public class SaleRefundRecord
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("referenceNumber")] public string ReferenceNumber { get; set; } = string.Empty;
    [JsonPropertyName("storeId")] public PopulatedRef? Store { get; set; }
    [JsonPropertyName("warehouseId")] public PopulatedRef? Warehouse { get; set; }
    [JsonPropertyName("refundDate"), JsonConverter(typeof(UtcToLocalDateTimeConverter))] public DateTime RefundDate { get; set; }
    [JsonPropertyName("customer")] public SaleRefundCustomer Customer { get; set; } = new();
    [JsonPropertyName("items")] public List<SaleRefundItemRecord> Items { get; set; } = new();
    [JsonPropertyName("totalQty")] public decimal TotalQty { get; set; }
    [JsonPropertyName("totalAmount")] public decimal TotalAmount { get; set; }
    [JsonPropertyName("payments")] public List<SaleRefundPaymentRecord> Payments { get; set; } = new();
    [JsonPropertyName("notes")] public string Notes { get; set; } = string.Empty;
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
    /// <summary>Who made the refund: a plain id on the list, the user on the details call.</summary>
    [JsonPropertyName("createdBy"), JsonConverter(typeof(UserRefConverter))] public UserRef? CreatedBy { get; set; }

    [JsonIgnore] public string DateDisplay => IstDateTime.Format(RefundDate);
    /// <summary>One-line summary for the "Today's Sale Refunds" side panel.</summary>
    [JsonIgnore] public string DisplayLine => $"#{ReferenceNumber}  ·  {IstDateTime.Format(RefundDate, IstDateTime.Time12h)}  ·  {CustomerDisplay}  ·  ₹{TotalAmount:N2}";
    [JsonIgnore] public string LocationName => Store?.HasValue == true ? Store.Name
        : Warehouse?.HasValue == true ? Warehouse.Name : "—";
    [JsonIgnore] public string CustomerDisplay => string.IsNullOrWhiteSpace(Customer.Name)
        ? (string.IsNullOrWhiteSpace(Customer.Mobile) ? "—" : Customer.Mobile)
        : (string.IsNullOrWhiteSpace(Customer.Mobile) ? Customer.Name : $"{Customer.Name} ({Customer.Mobile})");
    [JsonIgnore] public string ItemsSummary => string.Join(", ", Items.Select(i => $"{i.ProductName} ×{i.Qty:0.##}"));
    [JsonIgnore] public string ReasonSummary => string.Join(", ",
        Items.Select(i => $"{SaleRefundEnums.ReasonLabel(i.ReasonCode)} → {SaleRefundEnums.DispositionLabel(i.Disposition)}").Distinct());
    [JsonIgnore] public string PaidVia => string.Join(" + ",
        Payments.Select(p => $"{BusinessOpsEnums.PaymentModeLabel(p.Method)} ₹{p.Amount:N2}"));
}

/// <summary>Whole-result totals of the Sale Refund report (<c>GET /returns/refunds/summary</c>).</summary>
public class SaleRefundSummary
{
    [JsonPropertyName("count")] public int Count { get; set; }
    [JsonPropertyName("totalQty")] public decimal TotalQty { get; set; }
    [JsonPropertyName("totalAmount")] public decimal TotalAmount { get; set; }
}

public class SaleRefundCustomer
{
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("mobile")] public string Mobile { get; set; } = string.Empty;
}
