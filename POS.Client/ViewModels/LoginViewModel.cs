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

    public ObservableCollection<string> SavedUsernames { get; } = new();

    public event EventHandler<UserInfo>? LoginSuccess;

    public LoginViewModel(IAuthService authService, IUpdateService updateService)
    {
        _authService = authService;
        AppVersion = $"v{updateService.CurrentVersion}";
        RefreshSavedLogins();

        // Prefill most recently used login to speed up sign-in.
        var last = SavedLoginStore.LoadAll().FirstOrDefault();
        if (last != null)
        {
            Username = last.Username;
            Password = last.Password;
            RememberMe = true;
        }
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
        Username = saved.Username;
        Password = saved.Password;
        RememberMe = true;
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
