using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>
/// Per-module print template selection. Mirrors the server's
/// IPrintModuleSetting ({ template }).
/// </summary>
public class PrintModuleSetting
{
    [JsonPropertyName("template")]
    public string Template { get; set; } = string.Empty;
}

/// <summary>Print template choices, keyed by document type (server printSettings).</summary>
public class PrintSettings
{
    [JsonPropertyName("sale_invoice")]
    public PrintModuleSetting? SaleInvoice { get; set; }

    [JsonPropertyName("sale_estimate")]
    public PrintModuleSetting? SaleEstimate { get; set; }

    [JsonPropertyName("purchase")]
    public PrintModuleSetting? Purchase { get; set; }

    [JsonPropertyName("sale_return")]
    public PrintModuleSetting? SaleReturn { get; set; }

    [JsonPropertyName("purchase_return")]
    public PrintModuleSetting? PurchaseReturn { get; set; }

    [JsonPropertyName("warehouse_sale")]
    public PrintModuleSetting? WarehouseSale { get; set; }

    /// <summary>The warehouse's tax invoice of a franchise sale.</summary>
    [JsonPropertyName("franchise_sale")]
    public PrintModuleSetting? FranchiseSale { get; set; }

    /// <summary>The buying store's purchase copy of a franchise sale.</summary>
    [JsonPropertyName("franchise_purchase")]
    public PrintModuleSetting? FranchisePurchase { get; set; }
}

/// <summary>GST filing and calculation settings (server IGstSettings).</summary>
public class GstSettings
{
    [JsonPropertyName("registrationType")]
    public string RegistrationType { get; set; } = "regular";

    [JsonPropertyName("filingFrequency")]
    public string FilingFrequency { get; set; } = "monthly";

    [JsonPropertyName("hsnMinDigits")]
    public int HsnMinDigits { get; set; } = 4;

    [JsonPropertyName("ewayIntraStateMinValue")]
    public decimal EwayIntraStateMinValue { get; set; } = 50000;

    [JsonPropertyName("rcmEnabled")]
    public bool RcmEnabled { get; set; } = false;
}

/// <summary>Business-wide feature flags + print settings (server IBusinessSettings).</summary>
public class BusinessSettings
{
    [JsonPropertyName("enableGST")]
    public bool EnableGST { get; set; }

    [JsonPropertyName("enableEInvoice")]
    public bool EnableEInvoice { get; set; }

    [JsonPropertyName("allowNegativeStock")]
    public bool AllowNegativeStock { get; set; }

    [JsonPropertyName("businessType")]
    public string BusinessType { get; set; } = string.Empty;

    [JsonPropertyName("industryType")]
    public string IndustryType { get; set; } = string.Empty;

    [JsonPropertyName("printSettings")]
    public PrintSettings? PrintSettings { get; set; }

    [JsonPropertyName("gst")]
    public GstSettings Gst { get; set; } = new();
}

/// <summary>Business profile (GET/PATCH /business). Single record per business.</summary>
public class Business
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("gstin")]
    public string Gstin { get; set; } = string.Empty;

    [JsonPropertyName("phone")]
    public string Phone { get; set; } = string.Empty;

    [JsonPropertyName("email")]
    public string Email { get; set; } = string.Empty;

    [JsonPropertyName("address")]
    public EntityAddress Address { get; set; } = new();

    [JsonPropertyName("settings")]
    public BusinessSettings Settings { get; set; } = new();

    [JsonPropertyName("logo")]
    public string Logo { get; set; } = string.Empty;

    [JsonPropertyName("signature")]
    public string Signature { get; set; } = string.Empty;
}
