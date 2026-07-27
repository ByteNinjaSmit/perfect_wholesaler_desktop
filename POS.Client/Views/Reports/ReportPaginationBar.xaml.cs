using System.Windows.Controls;

namespace POS.Client.Views.Reports;

/// <summary>
/// Reusable pagination bar (rows-per-page + prev/next). Holds no logic of its
/// own — binds to the report view model (<c>ReportListViewModel</c>) supplied
/// as the inherited DataContext, same pattern as <see cref="ReportFilterBar"/>.
/// </summary>
public partial class ReportPaginationBar : UserControl
{
    public ReportPaginationBar()
    {
        InitializeComponent();
    }
}
