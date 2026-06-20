using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

public partial class FinancialYearViewModel : BaseViewModel
{
    private readonly IFinancialYearService _fyService;
    private readonly IPermissionService _permissions;

    [ObservableProperty] private string   _name      = string.Empty;
    [ObservableProperty] private DateTime _startDate = new(DateTime.Now.Year, 4, 1);
    [ObservableProperty] private DateTime _endDate   = new(DateTime.Now.Year + 1, 3, 31);

    // When true, "Save" carries forward balances from the current FY (start-new).
    [ObservableProperty] private bool _carryForward;

    public ObservableCollection<FinancialYear> Years { get; } = new();

    // FY is gated behind the BUSINESS module on the server.
    public bool CanCreate => _permissions.CanCreate(AppModules.Business);
    public bool CanClose  => _permissions.CanUpdate(AppModules.Business);

    public FinancialYearViewModel(IFinancialYearService fyService, IPermissionService permissions)
    {
        _fyService = fyService;
        _permissions = permissions;
    }

    [RelayCommand]
    public async Task InitAsync() => await LoadYearsAsync();

    [RelayCommand]
    public async Task SaveAsync()
    {
        if (!CanCreate) { SetError("You don't have permission to create financial years."); return; }
        if (string.IsNullOrWhiteSpace(Name)) { SetError("Financial year name is required (e.g. 2025-2026)."); return; }
        if (EndDate <= StartDate) { SetError("End date must be after start date."); return; }

        var request = new FinancialYearRequest
        {
            Name      = Name.Trim(),
            StartDate = StartDate.ToString("yyyy-MM-dd"),
            EndDate   = EndDate.ToString("yyyy-MM-dd"),
        };

        SetBusy(true, CarryForward ? "Starting new financial year…" : "Creating financial year…");
        try
        {
            var result = CarryForward
                ? await _fyService.StartNewAsync(request)
                : await _fyService.CreateAsync(request);

            if (result.Success)
            {
                SetBusy(false, CarryForward ? "New financial year started." : "Financial year created.");
                ClearForm();
                await LoadYearsAsync();
            }
            else { SetError(result.Message.Length > 0 ? result.Message : "Save failed."); }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, StatusMessage); }
    }

    [RelayCommand]
    public void ClearForm()
    {
        Name         = string.Empty;
        StartDate    = new DateTime(DateTime.Now.Year, 4, 1);
        EndDate      = new DateTime(DateTime.Now.Year + 1, 3, 31);
        CarryForward = false;
        ClearError();
    }

    [RelayCommand]
    public async Task CloseYearAsync(FinancialYear? fy)
    {
        if (fy == null) return;
        if (!CanClose) { SetError("You don't have permission to close financial years."); return; }
        if (fy.IsClosed) { SetError("This financial year is already closed."); return; }

        if (!DialogService.Confirm(
                $"Close financial year '{fy.Name}'?\n\nThis is permanent — no further entries can be posted to it.",
                "Confirm Close"))
            return;

        SetBusy(true, "Closing financial year…");
        try
        {
            var result = await _fyService.CloseAsync(fy.Id);
            if (result.Success) { SetBusy(false, "Financial year closed."); await LoadYearsAsync(); }
            else SetError(result.Message.Length > 0 ? result.Message : "Close failed.");
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, StatusMessage); }
    }

    private async Task LoadYearsAsync()
    {
        SetBusy(true, "Loading financial years…");
        try
        {
            var years = await _fyService.GetAllAsync();
            Years.Clear();
            foreach (var y in years.OrderByDescending(y => y.StartDate)) Years.Add(y);
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }
}
