using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.Views.OtherIncome;

namespace POS.Client.ViewModels;

/// <summary>Other Income — rent, commission, interest … recorded outside sales and posted to Cash &amp; Bank.</summary>
public partial class OtherIncomeViewModel : ScopedPagedListViewModel<OtherIncomeEntry>
{
    private readonly IOtherIncomeService _income;
    private readonly ICashBankService _cashBank;

    [ObservableProperty] private BusinessOpsEnums.Option? _selectedSourceFilter;
    [ObservableProperty] private decimal _totalIncome;

    public IReadOnlyList<BusinessOpsEnums.Option> SourceFilters => BusinessOpsEnums.IncomeSourceFilterOptions;

    protected override string EntityLabel => "income entries";

    public OtherIncomeViewModel(
        IOtherIncomeService income, ICashBankService cashBank,
        IStoreService storeService, IAuthService authService, IPermissionService permissions)
        : base(storeService, authService, permissions, AppModules.OtherIncome)
    {
        _income = income;
        _cashBank = cashBank;
        _selectedSourceFilter = SourceFilters[0];
    }

    partial void OnSelectedSourceFilterChanged(BusinessOpsEnums.Option? value) => ReloadFromFirstPage();

    protected override Task<PagedResponse<OtherIncomeEntry>> FetchAsync(string? storeId, int page, int limit) =>
        _income.ListAsync(storeId, SelectedSourceFilter?.Value, page, limit);

    protected override async Task AfterLoadAsync() =>
        TotalIncome = (await _income.GetStatsAsync(ScopedStoreId()))?.Total ?? 0;

    [RelayCommand]
    private async Task NewIncomeAsync()
    {
        if (!CanCreate) { DialogService.Warning("You don't have permission.", "Access Denied"); return; }
        var dlg = new OtherIncomeWindow(_income, StoreService, _cashBank, IsSuperAdmin, ScopedStoreId())
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        if (dlg.ShowDialog() == true) await LoadAsync();
    }
}
