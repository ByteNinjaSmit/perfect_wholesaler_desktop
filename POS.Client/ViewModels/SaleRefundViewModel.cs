using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.Views.SaleRefund;

namespace POS.Client.ViewModels;

/// <summary>Sale refunds without a bill: history list + the "New Refund" dialog.</summary>
public partial class SaleRefundViewModel : ScopedPagedListViewModel<SaleRefundRecord>
{
    private readonly ISaleRefundService _refunds;
    private readonly IProductService _products;
    private readonly IStockLocationProvider _locations;
    private readonly ICashBankService _cashBank;
    private readonly ICashSessionService _cashSessions;

    [ObservableProperty] private decimal _pageTotal;

    private static readonly IReadOnlyList<ExportColumn> ExportCols = ExportColumnBuilder.For<SaleRefundRecord>()
        .Text("Refund No", r => r.ReferenceNumber)
        .Text("Date", r => r.DateDisplay)
        .Text("Location", r => r.LocationName)
        .Text("Customer", r => r.CustomerDisplay)
        .Text("Items", r => r.ItemsSummary)
        .Text("Reason / Goods", r => r.ReasonSummary)
        .Currency("Amount", r => r.TotalAmount, ExportTotal.Sum)
        .Text("Paid Via", r => r.PaidVia)
        .Build();

    public override string ExportTitle => "Sale Refunds (No Bill)";
    public override IReadOnlyList<ExportColumn> ExportColumns => ExportCols;
    protected override string EntityLabel => "refunds";

    public SaleRefundViewModel(
        ISaleRefundService refunds, IProductService products, IStockLocationProvider locations,
        ICashBankService cashBank, ICashSessionService cashSessions,
        IStoreService storeService, IAuthService authService, IPermissionService permissions,
        ITabularExportService exporter)
        : base(storeService, authService, permissions, AppModules.Returns, exporter)
    {
        _refunds = refunds;
        _products = products;
        _locations = locations;
        _cashBank = cashBank;
        _cashSessions = cashSessions;
    }

    protected override Task<PagedResponse<SaleRefundRecord>> FetchAsync(string? storeId, int page, int limit) =>
        _refunds.ListAsync(storeId, page, limit);

    protected override Task AfterLoadAsync()
    {
        PageTotal = Items.Sum(r => r.TotalAmount);
        return Task.CompletedTask;
    }

    [RelayCommand]
    private async Task NewRefundAsync()
    {
        if (!CanCreate) { DialogService.Warning("You don't have permission.", "Access Denied"); return; }
        var window = new SaleRefundWindow(_refunds, _products, _locations, _cashBank, _cashSessions, ScopedStoreId())
        {
            Owner = System.Windows.Application.Current.MainWindow,
        };
        if (window.ShowDialog() == true) await LoadAsync();
    }
}
