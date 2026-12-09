using System.Windows;
using System.Windows.Controls;
using POS.Client.Models;

namespace POS.Client.Views.Reports.Controls;

/// <summary>Stats strip of a bill-list report (see the XAML). Pure presentation: bind <see cref="Summary"/> and <see cref="Totals"/>.</summary>
public partial class BillStatsStrip : UserControl
{
    public static readonly DependencyProperty SummaryProperty = DependencyProperty.Register(
        nameof(Summary), typeof(SalesReportSummary), typeof(BillStatsStrip), new PropertyMetadata(null));

    public static readonly DependencyProperty TotalsProperty = DependencyProperty.Register(
        nameof(Totals), typeof(FranchiseAccountTotals), typeof(BillStatsStrip), new PropertyMetadata(null));

    /// <summary>Bills / revenue / received / pending of the filtered set.</summary>
    public SalesReportSummary? Summary
    {
        get => (SalesReportSummary?)GetValue(SummaryProperty);
        set => SetValue(SummaryProperty, value);
    }

    /// <summary>Accounts totals — the cash / bank / UPI received split.</summary>
    public FranchiseAccountTotals? Totals
    {
        get => (FranchiseAccountTotals?)GetValue(TotalsProperty);
        set => SetValue(TotalsProperty, value);
    }

    public BillStatsStrip() => InitializeComponent();
}
