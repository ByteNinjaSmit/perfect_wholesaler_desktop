using CommunityToolkit.Mvvm.ComponentModel;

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

    protected void SetError(string message)
    {
        HasError = true;
        ErrorMessage = message;
        IsBusy = false;
        StatusMessage = string.Empty;
    }

    protected void ClearError()
    {
        HasError = false;
        ErrorMessage = string.Empty;
    }
}
