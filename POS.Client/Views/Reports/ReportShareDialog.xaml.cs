using System.Windows;
using POS.Client.ViewModels.Reports;

namespace POS.Client.Views.Reports;

/// <summary>Recipient picker for "Send on WhatsApp"; all logic lives in <see cref="ReportShareDialogViewModel"/>.</summary>
public partial class ReportShareDialog : Window
{
    public ReportShareDialog(ReportShareDialogViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.CloseRequested += sent => DialogResult = sent;
        Loaded += async (_, _) => await viewModel.LoadCommand.ExecuteAsync(null);
    }
}
