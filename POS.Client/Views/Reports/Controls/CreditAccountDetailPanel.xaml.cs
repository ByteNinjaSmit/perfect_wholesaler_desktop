using System.Windows;
using System.Windows.Controls;

namespace POS.Client.Views.Reports.Controls;

/// <summary>Bills / items and payments of one Credit Statement account. No logic: binds to <c>CreditAccountDetailState</c>.</summary>
public partial class CreditAccountDetailPanel : UserControl
{
    public CreditAccountDetailPanel() => InitializeComponent();

    /// <summary>False where the host already names the account (the View window).</summary>
    public bool ShowAccountName
    {
        get => AccountName.Visibility == Visibility.Visible;
        set => AccountName.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }
}
