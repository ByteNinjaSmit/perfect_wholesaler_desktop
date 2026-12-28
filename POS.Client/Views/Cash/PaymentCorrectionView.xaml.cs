using System.Windows;
using System.Windows.Controls;
using POS.Client.ViewModels;
using POS.Client.Views.Settings;

namespace POS.Client.Views.Cash;

public partial class PaymentCorrectionView : UserControl
{
    public PaymentCorrectionView(PaymentCorrectionViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.ShowEditor = editor => PaymentCorrectionWindow.Open(Window.GetWindow(this), editor);
        viewModel.DetailsRequested += details => RecordDetailsWindow.Open(Window.GetWindow(this), details);
        Loaded += async (_, _) => await viewModel.InitCommand.ExecuteAsync(null);
    }
}
