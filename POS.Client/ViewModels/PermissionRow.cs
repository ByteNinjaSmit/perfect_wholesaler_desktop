using CommunityToolkit.Mvvm.ComponentModel;

namespace POS.Client.ViewModels;

/// <summary>
/// One editable module row in the role permission matrix: the module's
/// friendly label/key plus its four CRUD toggles.
/// </summary>
public partial class PermissionRow : ObservableObject
{
    public string ModuleKey { get; }
    public string ModuleLabel { get; }

    [ObservableProperty] private bool _create;
    [ObservableProperty] private bool _read;
    [ObservableProperty] private bool _update;
    [ObservableProperty] private bool _delete;
    [ObservableProperty] private bool _export;

    public PermissionRow(string moduleKey, string moduleLabel)
    {
        ModuleKey = moduleKey;
        ModuleLabel = moduleLabel;
    }

    public bool HasAny => Create || Read || Update || Delete || Export;

    // Granting any write (or export) implies read access — keeps the matrix coherent.
    partial void OnCreateChanged(bool value) { if (value) Read = true; }
    partial void OnUpdateChanged(bool value) { if (value) Read = true; }
    partial void OnDeleteChanged(bool value) { if (value) Read = true; }
    partial void OnExportChanged(bool value) { if (value) Read = true; }
}
