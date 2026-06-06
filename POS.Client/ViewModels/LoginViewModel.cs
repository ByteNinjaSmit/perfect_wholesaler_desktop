using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

public partial class LoginViewModel : BaseViewModel
{
    private readonly IAuthService _authService;

    [ObservableProperty] private string _username = string.Empty;
    [ObservableProperty] private string _password = string.Empty;
    [ObservableProperty] private string _firmName = "Perfect Wholesaler";
    [ObservableProperty] private bool _isLoginEnabled = true;
    [ObservableProperty] private string _appVersion = "v1.0.0";

    public event EventHandler<UserInfo>? LoginSuccess;

    public LoginViewModel(IAuthService authService)
    {
        _authService = authService;
    }

    [RelayCommand]
    public async Task LoginAsync()
    {
        if (string.IsNullOrWhiteSpace(Username))
        {
            SetError("Username is required.");
            return;
        }
        if (string.IsNullOrWhiteSpace(Password))
        {
            SetError("Password is required.");
            return;
        }

        SetBusy(true, "Signing in...");
        IsLoginEnabled = false;
        ClearError();

        try
        {
            var result = await _authService.LoginAsync(new LoginRequest
            {
                Username = Username.Trim(),
                Password = Password
            });

            if (result.Success && result.User != null)
            {
                LoginSuccess?.Invoke(this, result.User);
            }
            else
            {
                SetError(result.Message);
                Password = string.Empty;
            }
        }
        finally
        {
            SetBusy(false);
            IsLoginEnabled = true;
        }
    }
}
