using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

/// <summary>
/// Staff ▸ Staff Settlement: per staff what the business owes (Payable = unpaid salary) and what the
/// staff owes (Credit = open advance), with a Pay action and the staff's settlement history.
/// </summary>
public partial class StaffSettlementViewModel : BaseViewModel
{
    private readonly IStaffSettlementService _service;
    private readonly IPermissionService _permissions;

    public ObservableCollection<StaffBalance> Rows { get; } = new();
    public ObservableCollection<StaffSettlementRecord> History { get; } = new();

    [ObservableProperty] private string _search = string.Empty;
    [ObservableProperty] private bool _onlyOpen = true;
    [ObservableProperty] private StaffBalance? _selectedRow;
    [ObservableProperty] private decimal _totalPayable;
    [ObservableProperty] private decimal _totalCredit;
    [ObservableProperty] private int _staffWithPayable;

    public bool CanPay => _permissions.CanUpdate(AppModules.StaffSalary);

    /// <summary>The view opens the settlement dialog; it returns true when a settlement was recorded.</summary>
    public event Func<StaffBalance, bool>? PayRequested;

    /// <summary>The view opens the receive-credit dialog; it returns true when money was received.</summary>
    public event Func<StaffBalance, bool>? ReceiveRequested;

    public StaffSettlementViewModel(IStaffSettlementService service, IPermissionService permissions)
    {
        _service = service;
        _permissions = permissions;
    }

    [RelayCommand]
    private async Task InitAsync() => await LoadAsync();

    [RelayCommand]
    private async Task RefreshAsync() => await LoadAsync();

    [RelayCommand]
    private async Task SearchAsync() => await LoadAsync();

    partial void OnOnlyOpenChanged(bool value) => _ = LoadAsync();

    partial void OnSelectedRowChanged(StaffBalance? value) => _ = LoadHistoryAsync(value);

    private async Task LoadAsync()
    {
        SetBusy(true, "Loading staff balances…");
        try
        {
            var keep = SelectedRow?.StaffId;
            var rows = await _service.GetBalancesAsync(Search, OnlyOpen);
            Rows.Clear();
            foreach (var r in rows) Rows.Add(r);
            TotalPayable = rows.Sum(r => r.Payable);
            TotalCredit = rows.Sum(r => r.Credit);
            StaffWithPayable = rows.Count(r => r.HasPayable);
            SelectedRow = rows.FirstOrDefault(r => r.StaffId == keep);
            SetBusy(false);
        }
        catch (Exception ex) { SetError(ex.Message); }
    }

    private async Task LoadHistoryAsync(StaffBalance? staff)
    {
        History.Clear();
        if (staff == null) return;
        try
        {
            foreach (var h in await _service.GetSettlementsAsync(staff.StaffId)) History.Add(h);
        }
        catch (Exception ex) { SetError(ex.Message); }
    }

    [RelayCommand]
    private async Task PayAsync(StaffBalance? row)
    {
        row ??= SelectedRow;
        if (row == null) { DialogService.Info("Select a staff member first.", StaffSettlementConstants.ScreenTitle); return; }
        if (!CanPay) { DialogService.Warning("You don't have permission to settle salary.", "Access Denied"); return; }
        if (PayRequested?.Invoke(row) == true) await LoadAsync();
    }

    [RelayCommand]
    private async Task ReceiveAsync(StaffBalance? row)
    {
        row ??= SelectedRow;
        if (row == null) { DialogService.Info("Select a staff member first.", StaffSettlementConstants.ScreenTitle); return; }
        if (!CanPay) { DialogService.Warning("You don't have permission to settle salary.", "Access Denied"); return; }
        if (!row.HasCredit) { DialogService.Info(StaffSettlementConstants.NoCredit, StaffSettlementConstants.ScreenTitle); return; }
        if (ReceiveRequested?.Invoke(row) == true) await LoadAsync();
    }
}
