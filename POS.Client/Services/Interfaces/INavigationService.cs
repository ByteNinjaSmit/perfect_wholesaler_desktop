namespace POS.Client.Services.Interfaces;

public interface INavigationService
{
    void NavigateTo(string viewName);
    void GoBack();
    string CurrentView { get; }
    event EventHandler<string> NavigationChanged;
}
