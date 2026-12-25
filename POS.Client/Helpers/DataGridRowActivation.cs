using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace POS.Client.Helpers;

/// <summary>
/// Attached behaviour of a list grid: runs <c>Command</c> with the row's item on a double-click on a data row, or
/// Enter on the selected row. Buttons inside the row, headers and empty space never run it.
/// </summary>
public static class DataGridRowActivation
{
    public static readonly DependencyProperty CommandProperty =
        DependencyProperty.RegisterAttached(
            "Command", typeof(ICommand), typeof(DataGridRowActivation), new PropertyMetadata(null, OnCommandChanged));

    public static ICommand? GetCommand(DependencyObject obj) => (ICommand?)obj.GetValue(CommandProperty);
    public static void SetCommand(DependencyObject obj, ICommand? value) => obj.SetValue(CommandProperty, value);

    private static void OnCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not DataGrid grid) return;
        grid.MouseDoubleClick -= OnMouseDoubleClick;
        grid.PreviewKeyDown -= OnPreviewKeyDown;
        if (e.NewValue is null) return;
        grid.MouseDoubleClick += OnMouseDoubleClick;
        grid.PreviewKeyDown += OnPreviewKeyDown;
    }

    /// <summary>Item of the data row under <paramref name="source"/>; null outside a row or on a button in it.</summary>
    public static object? RowItemAt(DependencyObject? source)
    {
        for (var node = source; node != null && node is not DataGrid; node = ParentOf(node))
        {
            if (IsButton(node)) return null;
            if (node is DataGridRow row) return row.Item;
        }
        return null;
    }

    /// <summary>True when <paramref name="source"/> is a button (or sits in one): the key or click belongs to it.</summary>
    public static bool IsOnButton(DependencyObject? source)
    {
        for (var node = source; node != null && node is not DataGrid; node = ParentOf(node))
            if (IsButton(node)) return true;
        return false;
    }

    // The row header is a ButtonBase too, but it is part of the row.
    private static bool IsButton(DependencyObject node) => node is ButtonBase and not DataGridRowHeader;

    private static DependencyObject? ParentOf(DependencyObject node) =>
        node is Visual or Visual3D ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);

    private static void OnMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        e.Handled = Run((DataGrid)sender, RowItemAt(e.OriginalSource as DependencyObject));
    }

    // Preview: by default the grid consumes Enter to move the selection down.
    private static void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || IsOnButton(e.OriginalSource as DependencyObject)) return;
        var grid = (DataGrid)sender;
        e.Handled = Run(grid, grid.SelectedItem);
    }

    private static bool Run(DataGrid grid, object? item)
    {
        var command = GetCommand(grid);
        if (item == null || command == null || !command.CanExecute(item)) return false;
        command.Execute(item);
        return true;
    }
}
