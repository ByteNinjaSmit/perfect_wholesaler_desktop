using System.Windows;
using POS.Client.ViewModels;

namespace POS.Client.Views.Staff;

/// <summary>Salary breakdown of one cycle; in Generate / Regenerate mode it also saves it.</summary>
public partial class SalaryPreviewWindow : Window
{
    private const double ReadOnlyWidth = 520;
    private const double EditableWidth = 820;

    public SalaryPreviewWindow(SalaryPreviewViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        // Wider when there is a form beside the breakdown (set before centring on the owner).
        Width = viewModel.IsEditable ? EditableWidth : ReadOnlyWidth;
        viewModel.Completed += () => DialogResult = true;
        Loaded += async (_, _) => await viewModel.InitCommand.ExecuteAsync(null);
    }
}
