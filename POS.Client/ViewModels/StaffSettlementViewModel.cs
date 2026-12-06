using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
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
    private readonly IStaffService _staffService;
    private CancellationTokenSource? _previewCts;

    public ObservableCollection<StaffBalance> Rows { get; } = new();
    public ObservableCollection<StaffSettlementRecord> History { get; } = new();

    [ObservableProperty] private string _search = string.Empty;
    [ObservableProperty] private bool _onlyOpen = true;
    [ObservableProperty] private StaffBalance? _selectedRow;
    [ObservableProperty] private decimal _totalPayable;
    [ObservableProperty] private decimal _totalCredit;
    [ObservableProperty] private int _staffWithPayable;

    // Attendance-based salary preview of the selected staff for the current month (dry run).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPreview))]
    private SalaryPreview? _preview;
    [ObservableProperty] private bool _isPreviewLoading;
    [ObservableProperty] private string _previewError = string.Empty;
    public bool HasPreview => Preview != null;

    public bool CanPay => _permissions.CanUpdate(AppModules.StaffSalary);

    /// <summary>The view opens the settlement dialog; it returns true when a settlement was recorded.</summary>
    public event Func<StaffBalance, bool>? PayRequested;

    /// <summary>The view opens the receive-credit dialog; it returns true when money was received.</summary>
    public event Func<StaffBalance, bool>? ReceiveRequested;

    public StaffSettlementViewModel(IStaffSettlementService service, IPermissionService permissions, IStaffService staffService)
    {
        _service = service;
        _permissions = permissions;
        _staffService = staffService;
    }

    [RelayCommand]
    private async Task InitAsync() => await LoadAsync();

    [RelayCommand]
    private async Task RefreshAsync() => await LoadAsync();

    [RelayCommand]
    private async Task SearchAsync() => await LoadAsync();

    partial void OnOnlyOpenChanged(bool value) => _ = LoadAsync();

    partial void OnSelectedRowChanged(StaffBalance? value)
    {
        _ = LoadHistoryAsync(value);
        _ = LoadPreviewAsync(value);
    }

    private async Task LoadPreviewAsync(StaffBalance? staff)
    {
        _previewCts?.Cancel();
        Preview = null;
        PreviewError = string.Empty;
        if (staff == null) { IsPreviewLoading = false; return; }
        var cts = new CancellationTokenSource();
        _previewCts = cts;
        try
        {
            await Task.Delay(StaffSettlementConstants.PreviewDebounceMs, cts.Token);
            IsPreviewLoading = true;
            var today = POS.Client.Helpers.IstDateTime.Today;
            var start = new DateTime(today.Year, today.Month, 1);
            var result = await _staffService.PreviewSalaryAsync(new GenerateSalaryRequest
            {
                StaffId = staff.StaffId,
                PeriodStart = start.ToString("yyyy-MM-dd"),
                PeriodEnd = start.AddMonths(1).AddDays(-1).ToString("yyyy-MM-dd"),
            });
            if (cts.IsCancellationRequested) return;
            if (result.Success && result.Data != null) Preview = result.Data;
            else PreviewError = result.Message.Length > 0 ? result.Message : StaffSettlementConstants.PreviewFailed;
        }
        catch (TaskCanceledException) { /* superseded by a newer selection */ }
        catch (Exception ex) { if (!cts.IsCancellationRequested) PreviewError = ex.Message; }
        finally { if (!cts.IsCancellationRequested) IsPreviewLoading = false; }
    }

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
