using System.Windows.Controls;
using POS.Client.ViewModels;

namespace POS.Client.Views.Staff;

public partial class StaffSalaryView : UserControl
{
    private readonly StaffSalaryViewModel _viewModel;

    public StaffSalaryView(StaffSalaryViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) => await _viewModel.InitCommand.ExecuteAsync(null);
    }
}
