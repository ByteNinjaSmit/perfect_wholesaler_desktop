using System.Windows.Media;

namespace POS.Client.Constants;

/// <summary>One printed line of the bill terms.</summary>
/// <param name="Text">The Marathi wording, printed as given.</param>
/// <param name="IsCondition">A condition of the line above it (printed indented under it).</param>
/// <param name="IsEmphasis">Printed bold, for the rule customers must not miss.</param>
public sealed record BillTermLine(string Text, bool IsCondition = false, bool IsEmphasis = false);

/// <summary>
/// Return / refund terms printed on every customer bill: the Sale Invoice and the
/// Sale Return, on both the thermal and the A4 layouts. Single source of truth, so the
/// four layouts can never drift apart.
/// </summary>
public static class BillTerms
{
    /// <summary>Heading above the terms ("Terms and Conditions").</summary>
    public const string Title = "नियम व अटी";

    /// <summary>Font with full Devanagari shaping on every supported Windows version.</summary>
    public const string FontFamilyName = "Nirmala UI";

    /// <summary><see cref="FontFamilyName"/> as a WPF font (x:Static does not type-convert strings).</summary>
    public static readonly FontFamily Font = new(FontFamilyName);

    public static readonly IReadOnlyList<BillTermLine> Lines = new[]
    {
        new BillTermLine("कोणत्याही परिस्थितीत आवड बदलल्यामुळे पैसे परत (Refund) मिळणार नाहीत.", IsEmphasis: true),
        new BillTermLine("खरेदी केल्यापासून 15 दिवसांच्या आत कपडे परत करता येतील:"),
        new BillTermLine("बिल असणे आवश्यक.", IsCondition: true),
        new BillTermLine("कपडे न वापरलेले असावेत.", IsCondition: true),
        new BillTermLine("मूळ टॅग आणि पॅकिंग व्यवस्थित असावे.", IsCondition: true),
        new BillTermLine("ग्राहकाने स्वतः नुकसान केले असल्यास Return स्वीकारले जाणार नाही."),
    };
}
