using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using POS.Client.Models;
using POS.Client.ViewModels;

namespace POS.Client.Views.Common;

/// <summary>
/// Header quick-search box (DataContext = <see cref="GlobalSearchViewModel"/>). Pure view glue:
/// section grouping, keyboard routing (Up/Down/Enter/Esc) and row clicks; all state lives in the VM.
/// </summary>
public partial class GlobalSearchBox : UserControl
{
    public GlobalSearchBox()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => GroupBySection();
    }

    private GlobalSearchViewModel? Vm => DataContext as GlobalSearchViewModel;

    /// <summary>The VM keeps results in section order, so grouping by section label preserves list order.</summary>
    private void GroupBySection()
    {
        if (Vm is null) return;
        var view = CollectionViewSource.GetDefaultView(Vm.Results);
        view.GroupDescriptions.Clear();
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(GlobalSearchResultItem.SectionLabel)));
    }

    /// <summary>Moves keyboard focus to the box (Ctrl+K from the main window).</summary>
    public void FocusSearch()
    {
        SearchInput.Focus();
        Keyboard.Focus(SearchInput);
        SearchInput.SelectAll();
    }

    private void SearchInput_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var vm = Vm;
        if (vm is null) return;

        switch (e.Key)
        {
            case Key.Down:
                vm.MoveSelection(+1);
                e.Handled = true;
                break;
            case Key.Up:
                vm.MoveSelection(-1);
                e.Handled = true;
                break;
            case Key.Enter:
                if (vm.IsOpen)
                {
                    vm.ActivateSelected();
                    e.Handled = true;
                }
                break;
            case Key.Escape:
                if (vm.IsOpen) vm.CloseCommand.Execute(null);
                else vm.Query = string.Empty;
                e.Handled = true;
                break;
        }
    }

    private void SearchInput_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) =>
        Vm?.ReopenIfHasResults();

    private void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        if (Vm is null) return;
        Vm.Query = string.Empty;
        FocusSearch();
    }

    private void ResultsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ResultsList.SelectedItem != null) ResultsList.ScrollIntoView(ResultsList.SelectedItem);
    }

    private void ResultItem_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is ListBoxItem { DataContext: GlobalSearchResultItem item })
        {
            Vm?.OpenResult(item);
            e.Handled = true;
        }
    }
}
