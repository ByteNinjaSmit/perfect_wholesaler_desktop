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
/// Reports ▸ Sale Refund Report. Every refund given to a customer without a bill, with the reason,
/// where the goods went and how it was paid out. Uses the shared filter bar: date range, financial
/// year, free-text search (refund no / customer / mobile / product) and the store / warehouse scope
/// picker. Store-scoped users are locked to their own store by the server.
/// </summary>
public partial class SaleRefundReportViewModel : ReportListViewModel
{
    private readonly ISaleRefundService _refunds;

    public ObservableCollection<SaleRefundRecord> Rows { get; } = new();

    [ObservableProperty] private SaleRefundRecord? _selectedRow;

    /// <summary>The view opens the read-only viewer for the loaded refund.</summary>
    public event Action<SaleRefundRecord>? ViewRefundRequested;

    protected override string ModuleKey => AppModules.Returns;
    public override bool SupportsScope => true;
    public override bool ShowTypeFilters => false;
    public override bool ShowStatusFilter => false;

    /// <summary>The server field-picker export belongs to the Sales module registry, not this report.</summary>
    public override bool CanChooseFields => false;

    // ── Whole-result totals (server aggregate, not just the visible page) ──
    private SaleRefundSummary _summary = new();
    public int RefundCount => _summary.Count;
    public decimal TotalQty => _summary.TotalQty;

    public SaleRefundReportViewModel(
        ISaleRefundService refunds,
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions,
        ITabularExportService exporter)
        : base(financialYearService, storeService, auth, permissions, exporter)
    {
        _refunds = refunds;
    }

    // -- Export (Excel / PDF) --
    private static readonly IReadOnlyList<ExportColumn> ExportCols = ExportColumnBuilder.For<SaleRefundRecord>()
        .Text("Refund No", r => r.ReferenceNumber)
        .Text("Date", r => r.DateDisplay)
        .Text("Location", r => r.LocationName)
        .Text("Customer", r => r.CustomerDisplay)
        .Text("Items", r => r.ItemsSummary)
        .Text("Reason / Goods", r => r.ReasonSummary)
        .Decimal("Qty", r => r.TotalQty, ExportTotal.Sum)
        .Currency("Refund Amount", r => r.TotalAmount, ExportTotal.Sum)
        .Text("Paid Via", r => r.PaidVia)
        .Text("Notes", r => r.Notes)
        .Build();

    public override string ExportTitle => "Sale Refund Report (No Bill)";
    public override IReadOnlyList<ExportColumn> ExportColumns => ExportCols;

    public override IReadOnlyList<ExportSection> ExportSections() => new List<ExportSection>
    {
        new("Refunds", new List<(string, string)>
        {
            ("Refunds", RefundCount.ToString()),
            ("Qty refunded", TotalQty.ToString("#,##0.##")),
            ("Refund amount", ExportFormatting.FormatInr(ResultTotal)),
        }),
    };

    /// <summary>Double-click / Enter / View: load the whole refund, then show it.</summary>
    [RelayCommand]
    private async Task ViewRefundAsync(SaleRefundRecord? row)
    {
        row ??= SelectedRow;
        if (row == null || string.IsNullOrWhiteSpace(row.Id)) return;
        SetBusy(true, "Loading refund…");
        try
        {
            var detail = await _refunds.GetByIdAsync(row.Id);
            if (detail == null) { SetError("Sale refund not found."); return; }
            ViewRefundRequested?.Invoke(detail);
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    protected override async Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct)
    {
        var result = await _refunds.ListReportAsync(query);
        return new ExportPage(result.Items.Cast<object>().ToList(), result.TotalCount);
    }

    protected override async Task LoadAsync()
    {
        var query = BuildQuery();
        var page = await _refunds.ListReportAsync(query);
        _summary = await _refunds.GetSummaryAsync(query) ?? new SaleRefundSummary();

        Rows.Clear();
        foreach (var r in page.Items) Rows.Add(r);

        TotalCount = page.TotalCount;
        TotalPages = Math.Max(1, page.TotalPages);
        ResultTotal = _summary.TotalAmount;
        OnPropertyChanged(nameof(RefundCount));
        OnPropertyChanged(nameof(TotalQty));
    }
}
