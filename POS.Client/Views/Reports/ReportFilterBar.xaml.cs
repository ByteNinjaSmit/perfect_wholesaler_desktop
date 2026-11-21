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
        // Reader bursts land in the report search box (only a detected scan is redirected).
        POS.Client.Helpers.BarcodeScanCapture.Attach(this, SearchBox, burstOnly: true);
    }
}
