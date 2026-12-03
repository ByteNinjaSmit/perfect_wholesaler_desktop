using System.Windows.Controls;

namespace POS.Client.Views.Reports;

/// <summary>
/// Reusable single scope picker. Pure view: it binds to the host's DataContext
/// (ShowScopePicker / ScopePickerOptions / SelectedScopePick / LockedStoreName).
/// </summary>
public partial class ScopePickerControl : UserControl
{
    public ScopePickerControl()
    {
        InitializeComponent();
    }
}
