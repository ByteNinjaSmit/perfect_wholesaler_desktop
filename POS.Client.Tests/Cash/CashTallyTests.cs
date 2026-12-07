using POS.Client.Helpers;
using Xunit;

namespace POS.Client.Tests.Cash;

public class CashTallyTests
{
    [Theory]
    [InlineData("1000", "1000", true)]
    [InlineData("1000.004", "1000", true)]
    [InlineData("1000.01", "1000", false)]
    [InlineData("999", "1000", false)]
    [InlineData("0", "0", true)]
    public void IsTallied_ComparesWholePaise(string counted, string expected, bool tallied)
        => Assert.Equal(tallied, CashTally.IsTallied(Parse(counted), Parse(expected)));

    [Theory]
    [InlineData("0", "Tallied ✓")]
    [InlineData("-50", "Short ₹50.00")]
    [InlineData("50", "Excess ₹50.00")]
    public void Describe_NamesTheDifference(string difference, string text)
        => Assert.Equal(text, CashTally.Describe(Parse(difference)));

    private static decimal Parse(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
