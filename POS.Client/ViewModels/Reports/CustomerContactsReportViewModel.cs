using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Reports ▸ Customer Contacts. Every distinct customer mobile on sale bills in the chosen
/// period / scope (most recent sale first), for extracting into other tools. Reuses the shared
/// filter bar (FY + date range + single scope picker + search by number) and pagination.
/// Store-scoped users are locked to their own store (base class + server token scope).
/// Export (Excel / PDF / CSV) and "Copy all" carry only the mobile numbers, one per row.
/// </summary>
public partial class CustomerContactsReportViewModel : ReportListViewModel
{
    private readonly ICustomerContactsReportService _report;
    private readonly IClipboardService _clipboard;

    public ObservableCollection<CustomerContactRow> Rows { get; } = new();
    [ObservableProperty] private bool _hasRows;

    protected override string ModuleKey => AppModules.Sales;
    public override bool SupportsScope => true;
    public override bool ShowTypeFilters => false;
    public override bool ShowStatusFilter => false;
    public override bool SupportsCsvExport => true;
    /// <summary>The server field-picker export is the Sales module's registry — not this report.</summary>
    public override bool CanChooseFields => false;

    public CustomerContactsReportViewModel(
        ICustomerContactsReportService report,
        IClipboardService clipboard,
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions,
        ITabularExportService exporter)
        : base(financialYearService, storeService, auth, permissions, exporter)
    {
        _report = report;
        _clipboard = clipboard;
    }

    protected override async Task LoadAsync()
    {
        var query = BuildQuery();
        var result = await _report.GetContactsAsync(query);

        Rows.Clear();
        var offset = (Math.Max(1, result.Page) - 1) * Math.Max(1, query.PageSize);
        for (var i = 0; i < result.Rows.Count; i++)
        {
            result.Rows[i].RowNumber = offset + i + 1;
            Rows.Add(result.Rows[i]);
        }
        HasRows = Rows.Count > 0;

        TotalCount = result.Total;
        TotalPages = Math.Max(1, result.TotalPages);
        Page = result.Page <= 0 ? Page : result.Page;
        ResultTotal = result.Total;
    }

    // -- Export (Excel / PDF / CSV): the mobile numbers only, one per row --
    private static readonly IReadOnlyList<ExportColumn> ExportCols = ExportColumnBuilder.For<CustomerContactRow>()
        .Text(CustomerContactsConstants.MobileHeader, r => r.Mobile)
        .Build();

    public override string ExportTitle => CustomerContactsConstants.Title;
    public override IReadOnlyList<ExportColumn> ExportColumns => ExportCols;

    protected override async Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct)
    {
        var result = await _report.GetContactsAsync(query);
        return new ExportPage(result.Rows.Cast<object>().ToList(), result.Total);
    }

    /// <summary>
    /// Copies every matching number (all pages, same filters as the screen) to the clipboard,
    /// one per line. Same permission as export: it extracts the whole list.
    /// </summary>
    [RelayCommand]
    private async Task CopyAllAsync()
    {
        if (!CanExport) return;
        SetBusy(true, CustomerContactsConstants.CopyingStatus);
        string status;
        try
        {
            BeginExport();
            var loaded = await ExportPageLoop.LoadAllAsync(
                (page, ct) => FetchExportPageAsync(page, ExportLimits.FetchPageSize, ct),
                ExportLimits.MaxRowsExcel);
            var mobiles = loaded.Rows.OfType<CustomerContactRow>().Select(r => r.Mobile).ToList();

            if (mobiles.Count == 0)
                status = CustomerContactsConstants.NothingToCopy;
            else if (_clipboard.TrySetText(CustomerContactsConstants.JoinMobiles(mobiles)))
                status = CustomerContactsConstants.CopiedStatus(mobiles.Count, loaded.TotalCount);
            else
            {
                SetError(CustomerContactsConstants.CopyFailed);
                return;
            }
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
            return;
        }
        SetBusy(false);
        StatusMessage = status;
    }
}
