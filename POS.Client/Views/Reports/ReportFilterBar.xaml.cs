using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using POS.Client.Constants;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Reports;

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

    /// <summary>Opens the shared WhatsApp recipient picker for whichever report hosts this bar.</summary>
    private void OnShareOnWhatsAppClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ReportListViewModel report || !report.CanShareOnWhatsApp) return;
        var shares = App.ServiceProvider?.GetService<IReportShareService>();
        if (shares == null) return;

        var dialogVm = new ReportShareDialogViewModel(shares, report.BuildShareContext());
        var dialog = new ReportShareDialog(dialogVm) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() != true || dialogVm.Result == null) return;

        var result = dialogVm.Result;
        if (result.DryRun)
        {
            DialogService.Info(
                "WhatsApp is not enabled on the server (dry run). The share was recorded but nothing was sent.",
                ReportShareConstants.DialogTitle);
            return;
        }
        DialogService.Info(
            $"{dialogVm.Context.ReportName} queued on WhatsApp for {result.Queued} recipient(s). It usually arrives within a minute.",
            ReportShareConstants.DialogTitle);
    }
}
