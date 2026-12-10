using System.Windows;
using POS.Client.ViewModels;

namespace POS.Client.Views.Staff;

public partial class RunPayrollWindow : Window
{
    public RunPayrollWindow(RunPayrollViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.InitCommand.ExecuteAsync(null);
        // Closing mid-run would hide which salaries were paid.
        Closing += (_, e) => e.Cancel = viewModel.IsRunning;
    }
}
