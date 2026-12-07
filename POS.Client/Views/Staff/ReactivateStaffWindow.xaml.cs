using System.Windows;
using POS.Client.ViewModels;

namespace POS.Client.Views.Staff;

public partial class ReactivateStaffWindow : Window
{
    /// <summary>The user chose to go and generate the pending final salary.</summary>
    public bool OpenSalaryRequested { get; private set; }

    public ReactivateStaffWindow(ReactivateStaffViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.Completed += reactivated =>
        {
            OpenSalaryRequested = !reactivated;
            DialogResult = true;
        };
    }
}
