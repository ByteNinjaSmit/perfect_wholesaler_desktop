using System.Windows;
using System.Windows.Input;
using POS.Client.ViewModels.Help;

namespace POS.Client.Views.Help;

/// <summary>
/// Non-modal Help window owned by <see cref="MainWindow"/>; the opener keeps a
/// single instance. Scaffold (WP-D0) - content is built in WP-D1.
/// </summary>
public partial class HelpWindow : Window
{
    private readonly HelpViewModel _vm;

    public HelpWindow(HelpViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            Close();
            e.Handled = true;
        };
    }

    /// <summary>Jump to the section for a navigation key (or a <see cref="Constants.HelpTargets"/> value).</summary>
    public void ShowSection(string? section)
    {
        _vm.RequestedSection = section;
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }
}
