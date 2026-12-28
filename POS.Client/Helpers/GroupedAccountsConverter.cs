using System.Globalization;
using System.Windows.Data;

namespace POS.Client.Helpers;

/// <summary>Account picker entries shown under "Cash" and "UPI / Bank" headings.</summary>
public sealed class GroupedAccountsConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not IReadOnlyList<AccountChoice> choices) return null;
        var view = new ListCollectionView(choices.ToList());
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(AccountChoice.GroupName)));
        return view;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
