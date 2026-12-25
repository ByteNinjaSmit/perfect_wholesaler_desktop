using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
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
        // PasswordBox.Password is not bindable — mirror VM changes (saved-login autofill) into it.
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(LoginViewModel.Password) && PasswordBox.Password != viewModel.Password)
                PasswordBox.Password = viewModel.Password;
            if (e.PropertyName == nameof(LoginViewModel.IsPasswordVisible)) SwapPasswordBoxes();
        };
        Loaded += (_, _) =>
        {
            PasswordBox.Password = viewModel.Password;
            // Prefilled login → jump straight to the button flow; otherwise start on username.
            if (string.IsNullOrEmpty(viewModel.Password)) UsernameBox.Focus();
            else PasswordBox.Focus();
        };
    }

    // The eye shows one of two boxes holding the same password; typing carries on at the end of it.
    private void SwapPasswordBoxes()
    {
        var show = _viewModel.IsPasswordVisible;
        var hadFocus = PasswordBox.IsKeyboardFocused || PasswordPlainBox.IsKeyboardFocused;

        PasswordPlainBox.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        PasswordBox.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        if (!hadFocus) return;

        UpdateLayout();
        Control active = show ? PasswordPlainBox : PasswordBox;
        active.Focus();
        EditingCommands.MoveToLineEnd.Execute(null, active);
    }

    private void SavedItem_Click(object sender, RoutedEventArgs e)
    {
        SavedPopup.IsOpen = false;
        PasswordBox.Focus();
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

    // Trim on blur (not per keystroke — resetting the box mid-typing would jump the caret).
    private void PasswordBox_LostFocus(object sender, RoutedEventArgs e)
    {
        var trimmed = PasswordBox.Password.Trim();
        if (trimmed != PasswordBox.Password)
            PasswordBox.Password = trimmed;
    }

    private void PasswordPlainBox_LostFocus(object sender, RoutedEventArgs e) =>
        _viewModel.Password = _viewModel.Password.Trim();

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
