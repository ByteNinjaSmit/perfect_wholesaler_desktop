using System.Windows;
using System.Windows.Controls;
using POS.Client.Models.Printing;

namespace POS.Client.Views.Common.Printing;

/// <summary>The shared A4 bill sheet. <see cref="Root"/> is what gets printed.</summary>
public partial class A4BillDocument : UserControl
{
    public A4BillDocument() => InitializeComponent();

    public FrameworkElement Root => PrintRoot;

    public A4BillModel? Model => DataContext as A4BillModel;

    public string Notice => BalanceNotice.Visibility == Visibility.Visible ? BalanceNoticeText.Text : string.Empty;

    public void Show(A4BillModel model) => DataContext = model;

    /// <summary>Screen-only warning above the sheet; never part of the printout.</summary>
    public void ShowNotice(string text)
    {
        BalanceNoticeText.Text = text;
        BalanceNotice.Visibility = Visibility.Visible;
    }
}
