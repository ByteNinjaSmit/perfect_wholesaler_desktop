using System.Windows;
using System.Windows.Controls;
using POS.Client.ViewModels.Reports;

namespace POS.Client.Views.Reports;

public partial class ProfitReportView : UserControl
{
    /// <summary>Most of the space under the figures the location cards may take; the product table keeps the rest.</summary>
    private const double LocationAreaShare = 0.5;

    private readonly ProfitReportViewModel _vm;

    public ProfitReportView(ProfitReportViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;

        Loaded += async (_, _) =>
        {
            if (_vm.InitCommand.CanExecute(null))
                await _vm.InitCommand.ExecuteAsync(null);
        };
    }

    // With many stores the cards scroll instead of squeezing the product table.
    private void Body_SizeChanged(object sender, SizeChangedEventArgs e) =>
        LocationScroll.MaxHeight = e.NewSize.Height * LocationAreaShare;
}
