using System.Windows.Controls;
using POS.Client.ViewModels;

namespace POS.Client.Views.Staff;

public partial class StaffBonusView : UserControl
{
    public StaffBonusView(StaffBonusViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.InitAsync();
    }
}
