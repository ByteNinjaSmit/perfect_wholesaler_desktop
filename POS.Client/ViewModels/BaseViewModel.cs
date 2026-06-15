using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Services;

namespace POS.Client.ViewModels;

public abstract partial class BaseViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private bool _hasError;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    protected void SetBusy(bool busy, string message = "")
    {
        IsBusy = busy;
        StatusMessage = message;
        if (!busy) HasError = false;
    }

    // Sets the inline error banner AND raises a popup, so the user always sees
    // why an action (e.g. saving) failed even on views that don't bind HasError.
    protected void SetError(string message)
    {
        ErrorMessage = string.IsNullOrWhiteSpace(message)
            ? "An unexpected error occurred. Please try again."
            : message;
        HasError = true;
        IsBusy = false;
        StatusMessage = string.Empty;
        DialogService.Error(ErrorMessage);
    }

    protected void ClearError()
    {
        HasError = false;
        ErrorMessage = string.Empty;
    }
}
