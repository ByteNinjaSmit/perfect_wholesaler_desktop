using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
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

    // -- Export (Excel / PDF) --
    private static readonly IReadOnlyList<ExportColumn> ExportCols = ExportColumnBuilder.For<OtherIncomeEntry>()
        .Date("Date", r => r.Date)
        .Text("Source", r => r.SourceDisplay)
        .Currency("Amount", r => r.Amount, ExportTotal.Sum)
        .Text("Payment Mode", r => r.PaymentModeLabel)
        .Text("Account", r => r.AccountName)
        .Text("Location", r => r.LocationName)
        .Text("Notes", r => r.Notes)
        .Build();

    public override string ExportTitle => "Other Income";
    public override IReadOnlyList<ExportColumn> ExportColumns => ExportCols;

    protected override IEnumerable<(string, string)> ExtraExportFilters() =>
        string.IsNullOrEmpty(SelectedSourceFilter?.Value) ? Enumerable.Empty<(string, string)>() : new[] { ("Source", SelectedSourceFilter!.Label) };

    protected override string EntityLabel => "income entries";

    public OtherIncomeViewModel(
        IOtherIncomeService income, ICashBankService cashBank,
        IStoreService storeService, IAuthService authService, IPermissionService permissions,
        ITabularExportService exporter)
        : base(storeService, authService, permissions, AppModules.OtherIncome, exporter)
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
