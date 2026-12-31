using System.Windows;
using System.Windows.Controls;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Reports;
using POS.Client.Views;

namespace POS.Client.Services;

/// <summary>Takes the user to a customer's Party Statement, the way the header quick search does.</summary>
public interface IStatementNavigator
{
    void OpenCustomer(string customerId, string name, string mobile);
}

public sealed class StatementNavigator : IStatementNavigator
{
    private const string ViewName = "PartyStatement";

    private readonly INavigationService _navigation;

    public StatementNavigator(INavigationService navigation) => _navigation = navigation;

    public void OpenCustomer(string customerId, string name, string mobile)
    {
        _navigation.NavigateTo(ViewName);
        // The new screen has not run its Loaded yet, so this pre-selection is honoured by its first load.
        // When navigation was refused the old screen is still shown and nothing matches.
        if (CurrentScreen() is PartyStatementViewModel statement) statement.PreselectCustomer(customerId, name, mobile);
    }

    private static object? CurrentScreen()
    {
        var main = Application.Current?.Windows.OfType<MainWindow>().FirstOrDefault();
        return ((main?.FindName("MainContent") as ContentControl)?.Content as FrameworkElement)?.DataContext;
    }
}
