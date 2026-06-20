using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

public partial class WarehouseSettingsViewModel : BaseViewModel
{
    private readonly IWarehouseService _warehouseService;
    private readonly IPermissionService _permissions;

    [ObservableProperty] private string _name        = string.Empty;
    [ObservableProperty] private string _phone       = string.Empty;
    [ObservableProperty] private string _email       = string.Empty;
    [ObservableProperty] private string _state       = string.Empty;
    [ObservableProperty] private string _city        = string.Empty;
    [ObservableProperty] private string _pincode     = string.Empty;
    [ObservableProperty] private string _fullAddress = string.Empty;
    [ObservableProperty] private bool   _isActive    = true;

    // True once a warehouse exists → PATCH; otherwise POST.
    [ObservableProperty] private bool _exists;

    public bool CanCreate => _permissions.CanCreate(AppModules.Warehouse);
    public bool CanUpdate => _permissions.CanUpdate(AppModules.Warehouse);
    public bool CanSave   => Exists ? CanUpdate : CanCreate;

    public WarehouseSettingsViewModel(IWarehouseService warehouseService, IPermissionService permissions)
    {
        _warehouseService = warehouseService;
        _permissions = permissions;
    }

    [RelayCommand]
    public async Task InitAsync()
    {
        SetBusy(true, "Loading warehouse…");
        try
        {
            var w = await _warehouseService.GetAsync();
            if (w != null)
            {
                Populate(w);
                Exists = true;
            }
            else
            {
                Exists = false;
                SetBusy(false, "No warehouse yet — fill the form to create one.");
            }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { if (!HasError) SetBusy(false, StatusMessage); }
    }

    [RelayCommand]
    public async Task SaveAsync()
    {
        if (!CanSave)
        {
            SetError("You don't have permission to save the warehouse.");
            return;
        }
        if (string.IsNullOrWhiteSpace(Name) || Name.Trim().Length < 2)
        {
            SetError("Warehouse name is required (min 2 characters).");
            return;
        }

        SetBusy(true, Exists ? "Updating warehouse…" : "Creating warehouse…");
        try
        {
            var request = BuildRequest();
            var result = Exists
                ? await _warehouseService.UpdateAsync(request)
                : await _warehouseService.CreateAsync(request);

            if (result.Success)
            {
                if (result.Data != null) Populate(result.Data);
                Exists = true;
                SetBusy(false, "Warehouse saved.");
            }
            else
            {
                SetError(result.Message.Length > 0 ? result.Message : "Save failed.");
            }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { OnPropertyChanged(nameof(CanSave)); }
    }

    private void Populate(Warehouse w)
    {
        Name        = w.Name;
        Phone       = w.Contact?.Phone ?? string.Empty;
        Email       = w.Contact?.Email ?? string.Empty;
        State       = w.Address?.State ?? string.Empty;
        City        = w.Address?.City ?? string.Empty;
        Pincode     = w.Address?.Pincode ?? string.Empty;
        FullAddress = w.Address?.FullAddress ?? string.Empty;
        IsActive    = w.IsActive;
    }

    private WarehouseRequest BuildRequest() => new()
    {
        Name = Name.Trim(),
        Address = new EntityAddress
        {
            State       = State.Trim(),
            City        = City.Trim(),
            Pincode     = Pincode.Trim(),
            FullAddress = FullAddress.Trim(),
        },
        Contact = new WarehouseContactRequest
        {
            Phone = Phone.Trim(),
            Email = string.IsNullOrWhiteSpace(Email) ? null : Email.Trim(),
        },
    };
}
