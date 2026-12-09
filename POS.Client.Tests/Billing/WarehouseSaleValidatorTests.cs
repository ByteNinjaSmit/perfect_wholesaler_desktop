using POS.Client.Helpers;
using POS.Client.Models;
using Xunit;

namespace POS.Client.Tests.Billing;

public class WarehouseSaleValidatorTests
{
    private const string GoodMobile = "9876543210";

    // ── Customer name ───────────────────────────────────────────────

    [Theory]
    [InlineData("Ramesh Traders")]
    [InlineData("M/S Shree Traders & Co.")]
    [InlineData("A1 (Wholesale) Mart-2")]
    [InlineData("  Patil   Stores  ")]   // trimmed + whitespace collapsed
    [InlineData("Jo")]                    // minimum length
    public void Name_ValidEnglishNames_Pass(string name)
        => Assert.True(WarehouseSaleValidator.ValidateCustomer(name, GoodMobile).Ok);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("A")]                                  // 1 char
    [InlineData("रमेश ट्रेडर्स")]                      // Devanagari
    [InlineData("1234 Traders")]                       // must start with a letter
    [InlineData("A1")]                                 // < 2 letters
    [InlineData("Shop @ Corner")]                      // '@' not allowed
    public void Name_Invalid_IsRejected_OnNameField(string name)
    {
        var r = WarehouseSaleValidator.ValidateCustomer(name, GoodMobile);
        Assert.False(r.Ok);
        Assert.Equal(CustomerField.Name, r.Field);
        Assert.Equal(IndianFormats.EnglishNameMessage, r.Message);
    }

    [Fact]
    public void Name_TooLong_IsRejected()
        => Assert.False(WarehouseSaleValidator.ValidateCustomer(new string('a', 101), GoodMobile).Ok);

    [Theory]
    [InlineData("Walk-in")]
    [InlineData("walk in")]
    [InlineData("WALK-IN")]
    [InlineData("  Walk   -  In ")]
    [InlineData("walkin")]
    public void Name_WalkIn_AnyCaseOrSpacing_IsRejected(string name)
    {
        var r = WarehouseSaleValidator.ValidateCustomer(name, GoodMobile);
        Assert.False(r.Ok);
        Assert.Equal(IndianFormats.WalkInNameMessage, r.Message);
        Assert.Equal(CustomerField.Name, r.Field);
    }

    // ── Mobile ──────────────────────────────────────────────────────

    [Theory]
    [InlineData("9876543210")]
    [InlineData("+91 98765 43210")]
    [InlineData("919876543210")]
    [InlineData("09876543210")]
    [InlineData("98765-43210")]
    public void Mobile_ValidForms_AreNormalisedAndAccepted(string mobile)
    {
        Assert.True(WarehouseSaleValidator.ValidateCustomer("Ramesh", mobile).Ok);
        Assert.Equal("9876543210", WarehouseSaleValidator.NormalizeMobile(mobile));
    }

    [Theory]
    [InlineData("")]
    [InlineData("5876543210")]   // must start 6-9
    [InlineData("987654321")]    // 9 digits
    [InlineData("98765432100")]  // 11 digits, no recognised prefix
    [InlineData("abcdefghij")]
    public void Mobile_Invalid_IsRejected_OnMobileField(string mobile)
    {
        var r = WarehouseSaleValidator.ValidateCustomer("Ramesh", mobile);
        Assert.False(r.Ok);
        Assert.Equal(CustomerField.Mobile, r.Field);
        Assert.Equal("Enter a valid 10-digit mobile number", r.Message);
    }

    [Fact]
    public void NameIsCheckedBeforeMobile()
    {
        var r = WarehouseSaleValidator.ValidateCustomer("", "");
        Assert.Equal(CustomerField.Name, r.Field);
    }

    [Fact]
    public void NormalizeName_CollapsesWhitespace()
        => Assert.Equal("Patil Stores", WarehouseSaleValidator.NormalizeName("  Patil   Stores "));

    // ── Line rates ──────────────────────────────────────────────────

    private static SaleInvoiceItem Line(decimal taxableRate) => new() { TaxableRate = taxableRate, RateWithGst = taxableRate };

    [Fact]
    public void Lines_AllPriced_Pass()
        => Assert.True(WarehouseSaleValidator.ValidateLines(new[] { Line(10), Line(0.5m) }).Ok);

    [Fact]
    public void Lines_ZeroRate_ReportsOneBasedLineNumber()
    {
        var r = WarehouseSaleValidator.ValidateLines(new[] { Line(10), Line(0), Line(5) });
        Assert.False(r.Ok);
        Assert.Equal("Line 2 has no rate (wholesale rate not set)", r.Message);
    }

    [Fact]
    public void Lines_FullyDiscountedLineWithRate_IsStillPriced()
        => Assert.True(WarehouseSaleValidator.ValidateLines(new[] { new SaleInvoiceItem { TaxableRate = 10, RateWithGst = 0, DiscountPercent = 100 } }).Ok);

    // ── Whole bill / held bills ─────────────────────────────────────

    [Fact]
    public void Held_Bill_SkipsCustomerRules_ButStillChecksRates()
    {
        Assert.True(WarehouseSaleValidator.Validate("", "", new[] { Line(10) }, isDraft: true).Ok);
        Assert.False(WarehouseSaleValidator.Validate("", "", new[] { Line(0) }, isDraft: true).Ok);
    }

    [Fact]
    public void Confirmed_Bill_EnforcesCustomerRules()
        => Assert.False(WarehouseSaleValidator.Validate("Walk-in", GoodMobile, new[] { Line(10) }, isDraft: false).Ok);
}
