using System.Globalization;
using System.Windows;
using POS.Client.Helpers;
using Xunit;

namespace POS.Client.Tests.BillDetail;

public class BillLifecycleTests
{
    [Theory]
    [InlineData("draft")]
    [InlineData("DRAFT")]
    [InlineData(" Draft ")]
    public void IsHold_TrueOnlyForDraft(string status) => Assert.True(BillLifecycle.IsHold(status));

    [Theory]
    [InlineData("confirmed")]
    [InlineData("cancelled")]
    [InlineData("completed")]
    [InlineData("pending")]
    [InlineData("approved")]
    [InlineData("")]
    [InlineData(null)]
    public void IsHold_FalseForSavedStatuses(string? status) => Assert.False(BillLifecycle.IsHold(status));

    [Theory]
    [InlineData("draft", Visibility.Visible)]
    [InlineData("confirmed", Visibility.Collapsed)]
    [InlineData("cancelled", Visibility.Collapsed)]
    [InlineData("completed", Visibility.Collapsed)]
    [InlineData("approved", Visibility.Collapsed)]
    [InlineData(null, Visibility.Collapsed)]
    public void HoldStatusConverter_ShowsTrashOnlyForHeldBills(string? status, Visibility expected)
    {
        var converter = new HoldStatusToVisibilityConverter();
        var result = converter.Convert(status, typeof(Visibility), null, CultureInfo.InvariantCulture);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("draft", Visibility.Collapsed)]
    [InlineData("confirmed", Visibility.Visible)]
    [InlineData("completed", Visibility.Visible)]
    [InlineData("approved", Visibility.Visible)]
    public void HoldStatusConverter_Invert_ShowsPrintOnlyForSavedBills(string? status, Visibility expected)
    {
        var converter = new HoldStatusToVisibilityConverter();
        var result = converter.Convert(status, typeof(Visibility),
            HoldStatusToVisibilityConverter.InvertParameter, CultureInfo.InvariantCulture);
        Assert.Equal(expected, result);
    }

    [Fact]
    public void HoldStatusConverter_NonStringValue_IsCollapsed()
    {
        var converter = new HoldStatusToVisibilityConverter();
        Assert.Equal(Visibility.Collapsed, converter.Convert(42, typeof(Visibility), null, CultureInfo.InvariantCulture));
    }
}
