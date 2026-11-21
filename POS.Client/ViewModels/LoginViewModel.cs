using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

public partial class LoginViewModel : BaseViewModel
{
    private readonly IAuthService _authService;

    [ObservableProperty] private string _email = string.Empty;
    [ObservableProperty] private string _password = string.Empty;
    [ObservableProperty] private string _firmName = "Perfect Wholesaler";
    [ObservableProperty] private bool _isLoginEnabled = true;
    [ObservableProperty] private string _appVersion = "v1.0.0";

    [ObservableProperty] private bool _rememberMe;
    [ObservableProperty] private bool _hasSavedLogins;

    public ObservableCollection<string> SavedEmails { get; } = new();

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
            Email = last.Email;
            Password = last.Password;
            RememberMe = true;
        }
    }

    private void RefreshSavedLogins()
    {
        SavedEmails.Clear();
        foreach (var l in SavedLoginStore.LoadAll())
            SavedEmails.Add(l.Email);
        HasSavedLogins = SavedEmails.Count > 0;
    }

    [RelayCommand]
    private void SelectSavedLogin(string? email)
    {
        var saved = string.IsNullOrWhiteSpace(email) ? null : SavedLoginStore.Find(email);
        if (saved == null) return;
        Email = saved.Email;
        Password = saved.Password;
        RememberMe = true;
        ClearError();
    }

    [RelayCommand]
    private void RemoveSavedLogin(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return;
        SavedLoginStore.Remove(email);
        RefreshSavedLogins();
    }

    private static bool IsValidEmail(string value) =>
        System.Net.Mail.MailAddress.TryCreate(value, out var addr) && addr.Address == value;

    [RelayCommand]
    public async Task LoginAsync()
    {
        if (string.IsNullOrWhiteSpace(Email))
        {
            SetError("Email address is required.");
            return;
        }
        if (!IsValidEmail(Email.Trim()))
        {
            SetError("Enter a valid email address (for example name@company.com).");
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
                Email    = Email.Trim(),
                Password = Password
            });

            if (result.Success && result.User != null)
            {
                if (RememberMe) SavedLoginStore.Save(Email, Password);
                else SavedLoginStore.Remove(Email);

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
