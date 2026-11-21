using System.Text;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Export;
using Xunit;

namespace POS.Client.Tests.Gst;

public class GstTests
{
    [Fact]
    public void CsvWriter_EscapesQuotesAndCommas()
    {
        var escaped = CsvWriter.Escape("Value, with comma");
        Assert.Equal("\"Value, with comma\"", escaped);

        var quotes = CsvWriter.Escape("Item \"Special\"");
        Assert.Equal("\"Item \"\"Special\"\"\"", quotes);

        var simple = CsvWriter.Escape("NormalText");
        Assert.Equal("NormalText", simple);
    }

    [Fact]
    public void CsvWriter_WritesBomAndRows()
    {
        var headers = new[] { "Doc No", "Customer", "Amount" };
        var rows = new[]
        {
            new[] { "INV-001", "Acme, Inc.", "1500.50" },
            new[] { "INV-002", "Simple Store", "200.00" },
        };

        var bytes = CsvWriter.Write(headers, rows);
        Assert.NotNull(bytes);

        // Check UTF-8 BOM
        var preamble = Encoding.UTF8.GetPreamble();
        Assert.True(bytes.Length > preamble.Length);
        for (var i = 0; i < preamble.Length; i++)
        {
            Assert.Equal(preamble[i], bytes[i]);
        }

        var text = Encoding.UTF8.GetString(bytes, preamble.Length, bytes.Length - preamble.Length);
        Assert.Contains("Doc No,Customer,Amount", text);
        Assert.Contains("INV-001,\"Acme, Inc.\",1500.50", text);
        Assert.Contains("INV-002,Simple Store,200.00", text);
    }

    [Fact]
    public void GstTableTotals_CalculatesTotalTaxCorrectly()
    {
        var totals = new GstTableTotals
        {
            Count = 5,
            Txval = 10000,
            Iamt = 1800,
            Camt = 0,
            Samt = 0,
            Csamt = 100,
        };

        Assert.Equal(1900, totals.TotalTax);
    }

    [Fact]
    public void GstWarning_IdentifiesSeverityAndBadge()
    {
        var err = new GstWarning { Severity = "error", Code = "MISSING_HSN", Message = "HSN is required" };
        Assert.True(err.IsError);
        Assert.False(err.IsWarning);
        Assert.False(err.IsInfo);
        Assert.Equal("🔴 Error", err.SeverityBadge);

        var warn = new GstWarning { Severity = "warning", Code = "HSN_TOO_SHORT", Message = "HSN under 4 digits" };
        Assert.True(warn.IsWarning);
        Assert.Equal("⚠️ Warning", warn.SeverityBadge);

        var info = new GstWarning { Severity = "info", Code = "UQC_DEFAULTED_OTH", Message = "Defaulted to OTH" };
        Assert.True(info.IsInfo);
        Assert.Equal("ℹ️ Info", info.SeverityBadge);
    }

    [Fact]
    public void EwayCandidate_EvaluatesMissingText()
    {
        var ready = new EwayCandidate { Missing = new List<string>() };
        Assert.False(ready.HasMissing);
        Assert.Equal("Ready", ready.MissingText);

        var missing = new EwayCandidate { Missing = new List<string> { "Pincode", "Place" } };
        Assert.True(missing.HasMissing);
        Assert.Equal("Pincode, Place", missing.MissingText);
    }

    [Fact]
    public void IndianFormats_ValidatesGstin()
    {
        Assert.True(IndianFormats.IsValidGstin(null));
        Assert.True(IndianFormats.IsValidGstin(""));
        Assert.True(IndianFormats.IsValidGstin("27ABCDE1234F1Z5"));
        Assert.False(IndianFormats.IsValidGstin("INVALID_GSTIN"));
        Assert.False(IndianFormats.IsValidGstin("27ABCDE1234F1Z")); // 14 chars
    }

    [Fact]
    public void Store_GstinProperty_Preserved()
    {
        var store = new Store
        {
            Id = "store-1",
            Name = "Franchise Store A",
            StoreType = "franchise",
            Gstin = "27ABCDE1234F1Z5",
        };

        Assert.True(store.IsFranchise);
        Assert.Equal("27ABCDE1234F1Z5", store.Gstin);
    }

    [Fact]
    public void BusinessSettings_GstSettingsDefaults()
    {
        var settings = new BusinessSettings();
        Assert.NotNull(settings.Gst);
        Assert.Equal("regular", settings.Gst.RegistrationType);
        Assert.Equal("monthly", settings.Gst.FilingFrequency);
        Assert.Equal(4, settings.Gst.HsnMinDigits);
        Assert.Equal(50000, settings.Gst.EwayIntraStateMinValue);
        Assert.False(settings.Gst.RcmEnabled);
    }
}
