using System.Windows.Controls;

namespace POS.Client.Views.Reports;

/// <summary>
/// Reusable report filter bar. Holds no logic of its own — it binds to the report
/// view model (<c>ReportListViewModel</c>) supplied as the inherited DataContext.
/// </summary>
public partial class ReportFilterBar : UserControl
{
    public ReportFilterBar()
    {
        InitializeComponent();
    }
}
