using System.Windows;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;
using POS.Client.Views.Settings;

namespace POS.Client.Services;

/// <summary>Opens the "Add preset roles" dialog. One implementation shared by Roles and Users screens.</summary>
public interface IRolePresetDialogService
{
    /// <summary>Shows the dialog modally. Returns the status text when at least one role was created, else null.</summary>
    Task<string?> ShowAsync();
}

public sealed class RolePresetDialogService : IRolePresetDialogService
{
    private readonly IRoleService _roleService;

    public RolePresetDialogService(IRoleService roleService) => _roleService = roleService;

    public Task<string?> ShowAsync()
    {
        var viewModel = new RolePresetsViewModel(_roleService);
        var window = new RolePresetsWindow(viewModel) { Owner = Application.Current?.MainWindow };
        window.ShowDialog();
        return Task.FromResult(viewModel.AnyCreated ? viewModel.ResultMessage : null);
    }
}
