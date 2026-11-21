using CommunityToolkit.Mvvm.ComponentModel;

namespace POS.Client.ViewModels.Help;

/// <summary>
/// View model of the Help window. Scaffold (WP-D0): only remembers which
/// section was requested; search, sections and topics arrive in WP-D1.
/// </summary>
public partial class HelpViewModel : BaseViewModel
{
    /// <summary>Navigation key (or <see cref="Constants.HelpTargets"/> value) Help was opened for.</summary>
    [ObservableProperty] private string? _requestedSection;
}
