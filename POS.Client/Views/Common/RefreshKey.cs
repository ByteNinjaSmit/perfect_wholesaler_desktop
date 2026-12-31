using System.Windows;
using System.Windows.Input;

namespace POS.Client.Views.Common;

/// <summary>F5 on a screen or window runs its refresh command.</summary>
public static class RefreshKey
{
    public static void Attach(UIElement element, ICommand refresh) => element.PreviewKeyDown += (_, e) =>
    {
        if (e.Key != Key.F5) return;
        if (refresh.CanExecute(null)) refresh.Execute(null);
        e.Handled = true;
    };
}
