using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

/// <summary>One selectable row of the "Add preset roles" dialog.</summary>
public partial class RolePresetItem : ObservableObject
{
    public RolePresetItem(RolePresetInfo info)
    {
        Key = info.Key;
        Name = info.Name;
        Description = info.Description;
        IsAdded = info.Created;
        Chips = RolePermissionSummary.Build(info.Permissions);
    }

    public string Key { get; }
    public string Name { get; }
    public string Description { get; }
    public bool IsAdded { get; }
    public bool CanSelect => !IsAdded;
    public IReadOnlyList<PermissionChip> Chips { get; }

    [ObservableProperty] private bool _isSelected;
}

/// <summary>
/// Drives the preset-role picker. The catalogue lives on the server (single source of
/// truth); this only lists it, lets the owner tick the ones to add and posts the choice.
/// </summary>
public partial class RolePresetsViewModel : BaseViewModel
{
    private readonly IRoleService _roleService;

    public ObservableCollection<RolePresetItem> Presets { get; } = new();

    [ObservableProperty] private int _selectedCount;
    [ObservableProperty] private bool _anyCreated;

    /// <summary>Outcome text after a successful apply, for the calling screen's status line.</summary>
    public string ResultMessage { get; private set; } = string.Empty;

    /// <summary>Raised when the dialog should close (after a successful apply).</summary>
    public event Action? CloseRequested;

    public RolePresetsViewModel(IRoleService roleService) => _roleService = roleService;

    public bool CanApply => SelectedCount > 0 && !IsBusy;
    public bool HasNotAdded => Presets.Any(p => !p.IsAdded);

    partial void OnSelectedCountChanged(int value) => OnPropertyChanged(nameof(CanApply));
    // IsBusy lives on BaseViewModel, so its change is observed here rather than via a partial hook.
    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(IsBusy)) OnPropertyChanged(nameof(CanApply));
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        SetBusy(true, "Loading presets…");
        try
        {
            var presets = await _roleService.GetPresetsAsync();
            foreach (var old in Presets) old.PropertyChanged -= OnItemChanged;
            Presets.Clear();
            foreach (var p in presets)
            {
                var item = new RolePresetItem(p);
                item.PropertyChanged += OnItemChanged;
                Presets.Add(item);
            }
            RecountSelection();
            OnPropertyChanged(nameof(HasNotAdded));
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    [RelayCommand]
    public void SelectAllNotAdded()
    {
        foreach (var p in Presets) p.IsSelected = !p.IsAdded;
    }

    [RelayCommand]
    public void ClearSelection()
    {
        foreach (var p in Presets) p.IsSelected = false;
    }

    [RelayCommand]
    public async Task ApplyAsync()
    {
        var keys = Presets.Where(p => p.IsSelected && !p.IsAdded).Select(p => p.Key).ToList();
        if (keys.Count == 0) { SetError("Tick at least one preset to add."); return; }

        SetBusy(true, "Adding roles…");
        try
        {
            var result = await _roleService.ApplyPresetsAsync(keys);
            if (!result.Success)
            {
                SetError(result.Message.Length > 0 ? result.Message : "Could not add the preset roles.");
                return;
            }

            AnyCreated = (result.Data?.Created.Count ?? 0) > 0;
            ResultMessage = RolePresetResultMapper.Describe(result.Data);
            SetBusy(false, ResultMessage);
            CloseRequested?.Invoke();
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, StatusMessage); }
    }

    private void OnItemChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RolePresetItem.IsSelected)) RecountSelection();
    }

    private void RecountSelection() => SelectedCount = Presets.Count(p => p.IsSelected);
}
