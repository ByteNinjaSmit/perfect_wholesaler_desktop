using System.Windows;
using POS.Client.ViewModels;

namespace POS.Client.Views.Settings;

/// <summary>Modal picker for ready-made roles. All logic lives in <see cref="RolePresetsViewModel"/>.</summary>
public partial class RolePresetsWindow : Window
{
    public RolePresetsWindow(RolePresetsViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.CloseRequested += () => Close();
        Loaded += async (_, _) => await viewModel.LoadCommand.ExecuteAsync(null);
    }
}
