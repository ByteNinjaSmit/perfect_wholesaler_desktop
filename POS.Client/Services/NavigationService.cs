using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class NavigationService : INavigationService
{
    private readonly Stack<string> _history = new();

    public string CurrentView { get; private set; } = "Dashboard";
    public event EventHandler<string>? NavigationChanged;

    public void NavigateTo(string viewName)
    {
        _history.Push(CurrentView);
        CurrentView = viewName;
        NavigationChanged?.Invoke(this, viewName);
    }

    public void GoBack()
    {
        if (_history.Count > 0)
        {
            CurrentView = _history.Pop();
            NavigationChanged?.Invoke(this, CurrentView);
        }
    }
}
