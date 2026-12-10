using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.Views.Staff;

namespace POS.Client.ViewModels;

/// <summary>Staff Bonus screen: the bonuses given in a period, and the Give Bonus form.</summary>
public partial class StaffBonusViewModel : BaseViewModel
{
    private const string Everyone = "";

    private readonly IStaffBonusService _bonuses;
    private readonly IStaffService _staffService;
    private readonly ICashBankService _cashBank;
    private readonly IPermissionService _permissions;

    // Dialog seam (replaceable for tests).
    public Action<GiveBonusViewModel> ShowGiveBonus { get; set; } = viewModel =>
        new GiveBonusWindow(viewModel) { Owner = Application.Current?.MainWindow }.ShowDialog();

    public ObservableCollection<StaffBonusRecord> Rows { get; } = new();
    public ObservableCollection<BonusStaffOption> StaffFilters { get; } = new();

    public IReadOnlyList<StaffEnums.Option> MethodFilters { get; } = new[]
    {
        new StaffEnums.Option { Value = Everyone, Label = "All methods" },
        new StaffEnums.Option
        {
            Value = StaffBonusConstants.MethodCashBank,
            Label = StaffBonusConstants.MethodLabel(StaffBonusConstants.MethodCashBank),
        },
        new StaffEnums.Option
        {
            Value = StaffBonusConstants.MethodGoods,
            Label = StaffBonusConstants.MethodLabel(StaffBonusConstants.MethodGoods),
        },
    };

    [ObservableProperty] private DateTime _fromDate = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    [ObservableProperty] private DateTime _toDate = DateTime.Today;
    [ObservableProperty] private BonusStaffOption? _staffFilter;
    [ObservableProperty] private StaffEnums.Option? _methodFilter;
    [ObservableProperty] private string _summaryText = string.Empty;
    [ObservableProperty] private string _emptyText = string.Empty;

    private List<BonusStaffOption> _staff = new();

    public bool CanGive => _permissions.CanCreate(AppModules.StaffIncentive);

    public StaffBonusViewModel(IStaffBonusService bonuses, IStaffService staffService,
        ICashBankService cashBank, IPermissionService permissions)
    {
        _bonuses = bonuses;
        _staffService = staffService;
        _cashBank = cashBank;
        _permissions = permissions;
        _methodFilter = MethodFilters[0];
    }

    public async Task InitAsync()
    {
        try
        {
            var paged = await _staffService.GetPagedAsync(1, StaffBonusConstants.StaffPickerSize,
                status: StaffEnums.StaffActive);
            _staff = paged.Items
                .Select(s => new BonusStaffOption(s.Id,
                    s.StaffCode.Length > 0 ? $"{s.Name} ({s.StaffCode})" : s.Name, s.StoreRef?.Id))
                .ToList();
        }
        catch (Exception ex) { SetError(ex.Message); }

        StaffFilters.Clear();
        StaffFilters.Add(new BonusStaffOption(Everyone, "All staff", null));
        foreach (var option in _staff) StaffFilters.Add(option);
        StaffFilter = StaffFilters[0];
        await LoadAsync();
    }

    [RelayCommand]
    private Task LoadAsync() => RunExclusiveAsync(async () =>
    {
        SetBusy(true, "Loading bonuses…");
        try
        {
            Rows.Clear();
            SummaryText = string.Empty;
            if (FromDate.Date > ToDate.Date)
            {
                EmptyText = "The From date is after the To date.";
                return;
            }
            var page = await _bonuses.GetBonusesAsync(FromDate, ToDate,
                StaffFilter?.Id is { Length: > 0 } id ? id : null,
                MethodFilter?.Value is { Length: > 0 } method ? method : null);
            foreach (var row in page.Data) Rows.Add(row);

            EmptyText = Rows.Count == 0 ? "No bonus was given for these filters." : string.Empty;
            var shown = $"{Rows.Count} bonus(es)  •  {ExportFormatting.FormatInr(Rows.Sum(r => r.Amount))}";
            SummaryText = page.Data.Count >= StaffBonusConstants.PageSize
                ? $"Latest {shown}. Narrow the dates to see older ones."
                : shown;
        }
        catch (Exception ex)
        {
            EmptyText = "Could not load staff bonuses.";
            SetError(ex.Message);
        }
        finally { SetBusy(false, string.Empty); }
    });

    [RelayCommand]
    private async Task GiveBonusAsync()
    {
        if (!CanGive) return;
        var viewModel = new GiveBonusViewModel(_bonuses, _cashBank, _staff, StaffFilter?.Id);
        await viewModel.LoadAccountsAsync();
        ShowGiveBonus(viewModel);
        if (viewModel.IsSaved) await LoadAsync();
    }
}
