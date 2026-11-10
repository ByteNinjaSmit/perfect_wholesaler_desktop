using System.Windows.Controls;
using POS.Client.ViewModels;

namespace POS.Client.Views.OtherIncome;

public partial class OtherIncomeView : UserControl
{
    public OtherIncomeView(OtherIncomeViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.InitCommand.ExecuteAsync(null);
    }
}
