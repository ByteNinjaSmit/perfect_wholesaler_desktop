using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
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

    [ObservableProperty] private bool _rememberMe;
    [ObservableProperty] private bool _hasSavedLogins;

    /// <summary>The eye button: the password is shown as plain text.</summary>
    [ObservableProperty] private bool _isPasswordVisible;

    /// <summary>
    /// False while the box holds a remembered password: on a shared PC the eye would otherwise show it to anyone.
    /// </summary>
    [ObservableProperty] private bool _canShowPassword = true;

    public ObservableCollection<string> SavedUsernames { get; } = new();

    public event EventHandler<UserInfo>? LoginSuccess;

    public LoginViewModel(IAuthService authService, IUpdateService updateService)
    {
        _authService = authService;
        AppVersion = $"v{updateService.CurrentVersion}";
        RefreshSavedLogins();

        // Prefill most recently used login to speed up sign-in.
        var last = SavedLoginStore.LoadAll().FirstOrDefault();
        if (last != null) FillSavedLogin(last.Username, last.Password);
    }

    /// <summary>Fills in a remembered login; its password stays hidden until the box is cleared.</summary>
    public void FillSavedLogin(string username, string password)
    {
        IsPasswordVisible = false;
        CanShowPassword = false;
        Username = username;
        Password = password;
        RememberMe = true;
    }

    // One character means the remembered password was selected and typed over.
    partial void OnPasswordChanged(string value)
    {
        if (value.Length <= 1) CanShowPassword = true;
    }

    private void RefreshSavedLogins()
    {
        SavedUsernames.Clear();
        foreach (var l in SavedLoginStore.LoadAll())
            SavedUsernames.Add(l.Username);
        HasSavedLogins = SavedUsernames.Count > 0;
    }

    [RelayCommand]
    private void SelectSavedLogin(string? username)
    {
        var saved = string.IsNullOrWhiteSpace(username) ? null : SavedLoginStore.Find(username);
        if (saved == null) return;
        FillSavedLogin(saved.Username, saved.Password);
        ClearError();
    }

    [RelayCommand]
    private void RemoveSavedLogin(string? username)
    {
        if (string.IsNullOrWhiteSpace(username)) return;
        SavedLoginStore.Remove(username);
        RefreshSavedLogins();
    }

    [RelayCommand]
    public async Task LoginAsync()
    {
        // No format check here — the server decides whether the credentials match.
        var username = UsernamePolicy.Normalize(Username);
        if (username.Length == 0)
        {
            SetError("Username is required.");
            return;
        }
        Password = Password.Trim();
        if (string.IsNullOrEmpty(Password))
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
                Username = username,
                Password = Password
            });

            if (result.Success && result.User != null)
            {
                if (RememberMe) SavedLoginStore.Save(username, Password);
                else SavedLoginStore.Remove(username);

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
