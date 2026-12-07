using System.Windows;
using POS.Client.ViewModels;

namespace POS.Client.Views.Staff;

public partial class DeactivateStaffWindow : Window
{
    public DeactivateStaffWindow(DeactivateStaffViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.Completed += () => DialogResult = true;
    }
}
