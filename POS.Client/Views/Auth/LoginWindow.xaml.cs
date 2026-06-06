using System.Windows;
using System.Windows.Input;
using POS.Client.Models;
using POS.Client.ViewModels;

namespace POS.Client.Views.Auth;

public partial class LoginWindow : Window
{
    private readonly LoginViewModel _viewModel;

    public LoginWindow(LoginViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        viewModel.LoginSuccess += OnLoginSuccess;
        Loaded += (_, _) => UsernameBox.Focus();
    }

    private void OnLoginSuccess(object? sender, UserInfo user)
    {
        DialogResult = true;
        Close();
    }

    private void PasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        _viewModel.Password = PasswordBox.Password;
    }

    private void Border_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
            DragMove();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Application.Current.Shutdown();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _viewModel.IsLoginEnabled)
            _viewModel.LoginCommand.Execute(null);
        if (e.Key == Key.Escape)
            Application.Current.Shutdown();
        base.OnKeyDown(e);
    }
}
