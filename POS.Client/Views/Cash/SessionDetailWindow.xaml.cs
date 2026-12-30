using System.Windows;
using POS.Client.ViewModels.Sessions;

namespace POS.Client.Views.Cash;

/// <summary>Read-only window of a cash session: money flow, checks and note counts.</summary>
public partial class SessionDetailWindow : Window
{
    public SessionDetailWindow(SessionDetailViewModel viewModel)
    {
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.LoadAsync();
    }
}
