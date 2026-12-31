using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Loading / empty / error of one list, as <c>ListStateOverlay</c> shows it. A failed load shows its error (never an
/// empty list), and a reply that arrives after a newer request was started is ignored.
/// </summary>
public sealed partial class ListLoadState : ObservableObject
{
    private int _latest;

    public ListLoadState(Func<Task> retry) => RetryCommand = new AsyncRelayCommand(retry);

    public IAsyncRelayCommand RetryCommand { get; }

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasError))] private string _errorMessage = string.Empty;

    public bool HasError => ErrorMessage.Length > 0;

    /// <param name="fetch">Asks the server.</param>
    /// <param name="show">Puts the answer on screen.</param>
    /// <param name="clear">Takes the old rows off screen when the request failed.</param>
    /// <param name="isEmpty">Read after <paramref name="show"/>.</param>
    public async Task RunAsync<T>(Func<Task<T>> fetch, Action<T> show, Action clear, Func<bool> isEmpty)
    {
        var request = ++_latest;
        IsLoading = true;
        IsEmpty = false;
        ErrorMessage = string.Empty;
        try
        {
            var result = await fetch();
            if (request != _latest) return;
            show(result);
            IsEmpty = isEmpty();
        }
        catch (Exception ex)
        {
            if (request != _latest) return;
            clear();
            ErrorMessage = ex.Message;
        }
        finally
        {
            if (request == _latest) IsLoading = false;
        }
    }
}
