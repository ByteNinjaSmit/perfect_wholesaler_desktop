using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.ViewModels.Staffing;

namespace POS.Client.Views.Staff;

public partial class StaffHubView : UserControl
{
    private readonly StaffHubViewModel _viewModel;

    public StaffHubView(StaffHubViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        SalaryHost.Content = new StaffSalaryView(viewModel.Salary);
        Loaded += async (_, _) => await _viewModel.InitCommand.ExecuteAsync(null);
    }

    /// <summary>Opens the tab a navigation key belongs to.</summary>
    public void Open(string navKey) => _viewModel.Open(navKey);

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.Enter && SearchBox.IsKeyboardFocused)
        {
            // The box updates with a delay: Enter must act on what is typed now.
            SearchBox.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            _viewModel.SearchEnterCommand.Execute(null);
            e.Handled = true;
            return;
        }
        if (e.Key != Key.F5) return;
        _viewModel.RefreshCommand.Execute(null);
        e.Handled = true;
    }
}
