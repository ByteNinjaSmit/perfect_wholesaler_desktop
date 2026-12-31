using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Staffing;

/// <summary>One person's money history, newest first, for the side panel.</summary>
public partial class StaffPersonMoneyViewModel : ObservableObject
{
    private readonly IStaffMoneyService _money;
    private readonly ISalarySlipLauncher _slips;
    private readonly IPermissionService _permissions;
    private readonly Func<DateTime> _today;
    private string _staffId = string.Empty;
    private int _page;
    private int _version;

    /// <summary>A slip that could not be opened (message, title); replaceable for tests.</summary>
    public Action<string, string> Warn { get; set; } = DialogService.Warning;

    public StaffPersonMoneyViewModel(IStaffMoneyService money, ISalarySlipLauncher slips,
        IPermissionService permissions, Func<DateTime>? today = null)
    {
        _money = money;
        _slips = slips;
        _permissions = permissions;
        _today = today ?? (() => IstDateTime.Today);
    }

    public ObservableCollection<StaffMoneyRow> Rows { get; } = new();

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _hasMore;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRetry))]
    private string _errorMessage = string.Empty;
    [ObservableProperty] private string _emptyText = string.Empty;

    public bool CanRead => StaffMoneyRights.CanRead(_permissions);
    public bool CanRetry => ErrorMessage.Length > 0;

    public Task ShowAsync(string staffId)
    {
        if (staffId != _staffId) Rows.Clear();
        _staffId = staffId;
        return LoadAsync(1);
    }

    [RelayCommand]
    private Task LoadMoreAsync() => HasMore && !IsLoading ? LoadAsync(_page + 1) : Task.CompletedTask;

    [RelayCommand]
    private Task RetryAsync() => LoadAsync(1);

    private async Task LoadAsync(int page)
    {
        var version = ++_version;
        ErrorMessage = EmptyText = string.Empty;
        if (!CanRead || _staffId.Length == 0)
        {
            Rows.Clear();
            HasMore = false;
            return;
        }

        IsLoading = true;
        try
        {
            var result = await _money.GetAsync(
                new StaffMoneyQuery(StaffMoneyConstants.HistoryStart, _today().Date, _staffId),
                page, StaffMoneyConstants.PersonPageSize);
            if (version != _version) return;
            if (page == 1) Rows.Clear();
            var canSlip = _permissions.CanRead(AppModules.StaffSalary);
            // Receive Back has its own button in the panel.
            foreach (var row in result.Rows) Rows.Add(row.ApplyRights(canReceive: false, canSlip));
            _page = page;
            HasMore = page < result.TotalPages;
            EmptyText = Rows.Count == 0 ? "No money history yet." : string.Empty;
        }
        catch (Exception ex)
        {
            if (version != _version) return;
            if (page == 1) Rows.Clear();
            HasMore = false;
            ErrorMessage = $"Could not load the money history: {ex.Message}";
        }
        finally
        {
            if (version == _version) IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task SlipAsync(StaffMoneyRow? row)
    {
        if (row is not { ShowSlip: true }) return;
        try { await _slips.ShowAsync(row.SourceId!); }
        catch (Exception ex) { Warn(ex.Message, "Payslip"); }
    }
}
