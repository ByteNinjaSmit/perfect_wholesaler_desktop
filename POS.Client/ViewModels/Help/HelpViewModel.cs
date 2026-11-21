using System.Text;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Models.Help;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Help;

/// <summary>
/// View model of the Help window: section list, the shortcut table and how-to
/// topics of the selected section, and a debounced search across everything the
/// user is allowed to see.
/// </summary>
public partial class HelpViewModel : BaseViewModel
{
    private static readonly IReadOnlyList<ShortcutEntry> NoShortcuts = Array.Empty<ShortcutEntry>();
    private static readonly IReadOnlyList<HelpTopic> NoTopics = Array.Empty<HelpTopic>();

    private readonly IHelpContentService _content;
    private readonly IPermissionService _permissions;
    private IReadOnlyList<HelpSection> _allSections = Array.Empty<HelpSection>();
    private HelpSection? _contextSection;
    private CancellationTokenSource? _searchDelay;

    public HelpViewModel(IHelpContentService content, IPermissionService permissions)
    {
        _content = content;
        _permissions = permissions;
        _allSections = content.GetSections(permissions);
        _sections = _allSections;
        if (content.LoadError is not null)
        {
            HasError = true;
            ErrorMessage = "The Help content could not be loaded. Please reinstall or update the application.";
        }
        ShowFor(null);
    }

    /// <summary>Navigation key (or <see cref="HelpTargets"/> value) Help was last opened for.</summary>
    [ObservableProperty] private string? _requestedSection;

    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private IReadOnlyList<HelpSection> _sections;
    [ObservableProperty] private HelpSection? _selectedSection;
    [ObservableProperty] private IReadOnlyList<ShortcutEntry> _visibleShortcuts = NoShortcuts;
    [ObservableProperty] private IReadOnlyList<HelpTopic> _visibleTopics = NoTopics;
    /// <summary>False limits the section list to the current screen's section plus the global one.</summary>
    [ObservableProperty] private bool _showAllSections = true;
    /// <summary>True shows every how-to guide instead of one section's shortcuts.</summary>
    [ObservableProperty] private bool _showHowToOnly;
    [ObservableProperty] private string _currentScreenTitle = string.Empty;
    [ObservableProperty] private string _heading = string.Empty;
    [ObservableProperty] private bool _hasNoResults;

    /// <summary>Raised when the user asks to print / save the visible text; the window does the printing.</summary>
    public event Action<string, string>? PrintRequested;

    /// <summary>True while the search box has text (results then span all sections).</summary>
    public bool IsSearching => !string.IsNullOrWhiteSpace(SearchText);

    /// <summary>Re-targets Help: opens on the section of <paramref name="target"/> (a nav key), or the how-to guides.</summary>
    public void ShowFor(string? target)
    {
        RequestedSection = target;
        SearchText = string.Empty;

        if (target == HelpTargets.HowTo)
        {
            _contextSection = null;
            CurrentScreenTitle = "How-to guides";
            ShowHowToOnly = true;
            RebuildSections();
            SelectedSection = null;
            Refresh();
            return;
        }

        _contextSection = _content.SectionForScreen(target)
                          ?? _allSections.FirstOrDefault(s => s.Id == HelpContentKeys.GlobalSectionId);
        CurrentScreenTitle = _contextSection?.Title ?? string.Empty;
        ShowHowToOnly = false;
        RebuildSections();
        SelectedSection = _contextSection is not null && Sections.Contains(_contextSection)
            ? _contextSection
            : Sections.FirstOrDefault();
        Refresh();
    }

    /// <summary>Applies the pending search text immediately (skips the debounce).</summary>
    public void ApplySearchNow()
    {
        _searchDelay?.Cancel();
        Refresh();
    }

    partial void OnSearchTextChanged(string value)
    {
        _searchDelay?.Cancel();
        if (string.IsNullOrWhiteSpace(value))
        {
            Refresh();
            return;
        }
        _ = DebouncedRefreshAsync();
    }

    partial void OnSelectedSectionChanged(HelpSection? value)
    {
        // Picking a section in the list leaves the "all how-to guides" view.
        if (value is not null && ShowHowToOnly) ShowHowToOnly = false;
        else Refresh();
    }

    partial void OnShowHowToOnlyChanged(bool value)
    {
        if (!value && SelectedSection is null)
            SelectedSection = _contextSection is not null && Sections.Contains(_contextSection)
                ? _contextSection
                : Sections.FirstOrDefault();
        else Refresh();
    }

    partial void OnShowAllSectionsChanged(bool value)
    {
        RebuildSections();
        if (SelectedSection is null || !Sections.Contains(SelectedSection))
            SelectedSection = Sections.FirstOrDefault();
    }

    [RelayCommand]
    private void ClearSearch() => SearchText = string.Empty;

    [RelayCommand]
    private void CopyText()
    {
        try
        {
            Clipboard.SetText(BuildPlainText());
            StatusMessage = "Copied to clipboard.";
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.ExternalException or InvalidOperationException)
        {
            StatusMessage = "Could not access the clipboard. Please try again.";
        }
    }

    [RelayCommand]
    private void Print() => PrintRequested?.Invoke($"Keyboard Shortcuts - {Heading}", BuildPlainText());

    /// <summary>The visible shortcuts and topics as plain text (for copy and print).</summary>
    public string BuildPlainText()
    {
        var sb = new StringBuilder();
        sb.AppendLine(Heading).AppendLine();

        if (VisibleShortcuts.Count > 0)
        {
            var width = VisibleShortcuts.Max(s => s.Display.Length) + 2;
            foreach (var s in VisibleShortcuts)
            {
                sb.Append(s.Display.PadRight(width)).Append(s.Action);
                if (!string.IsNullOrWhiteSpace(s.Notes)) sb.Append(" (").Append(s.Notes).Append(')');
                sb.AppendLine();
            }
            sb.AppendLine();
        }

        foreach (var topic in VisibleTopics)
        {
            sb.AppendLine(topic.Title);
            for (var i = 0; i < topic.Steps.Count; i++)
                sb.Append("  ").Append(i + 1).Append(". ").AppendLine(topic.Steps[i]);
            sb.AppendLine();
        }
        return sb.ToString().TrimEnd();
    }

    private async Task DebouncedRefreshAsync()
    {
        var cts = _searchDelay = new CancellationTokenSource();
        try
        {
            await Task.Delay(HelpContentKeys.SearchDebounceMs, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        Refresh();
    }

    private void RebuildSections()
    {
        Sections = ShowAllSections || _contextSection is null
            ? _allSections
            : _allSections
                .Where(s => s.Id == _contextSection.Id || s.Id == HelpContentKeys.GlobalSectionId)
                .ToList();
    }

    private void Refresh()
    {
        if (IsSearching)
        {
            var result = _content.Search(SearchText, _permissions);
            VisibleShortcuts = result.Shortcuts;
            VisibleTopics = result.Topics;
            Heading = $"Search results for \"{SearchText.Trim()}\"";
        }
        else if (ShowHowToOnly)
        {
            VisibleShortcuts = NoShortcuts;
            VisibleTopics = _allSections.SelectMany(s => _content.GetTopics(s.Id)).ToList();
            Heading = "How-to guides";
        }
        else if (SelectedSection is { } section)
        {
            VisibleShortcuts = _content.GetShortcuts(section.Id);
            VisibleTopics = _content.GetTopics(section.Id);
            Heading = section.Title;
        }
        else
        {
            VisibleShortcuts = NoShortcuts;
            VisibleTopics = NoTopics;
            Heading = string.Empty;
        }
        HasNoResults = VisibleShortcuts.Count == 0 && VisibleTopics.Count == 0;
    }
}
