using System.Windows;
using POS.Client.ViewModels;

namespace POS.Client.Views.Staff;

/// <summary>Read-only staff details: profile, earned-to-date and every tracked record.</summary>
public partial class StaffViewWindow : Window
{
    public StaffViewWindow(StaffViewViewModel viewModel, Models.Staff staff)
    {
        InitializeComponent();
        DataContext = viewModel;
        Title = $"Staff Details - {staff.Name}";
        Loaded += async (_, _) => await viewModel.LoadAsync(staff);
    }
}
