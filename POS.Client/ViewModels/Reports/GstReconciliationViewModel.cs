using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// GST Reconciliation: outward tax (sales) vs inward tax / ITC (purchases) for a date
/// range, the net payable (or ITC carry-forward), a rate-wise grid and a list of
/// data-quality anomalies. Reuses the shared report filter bar (FY + date range + store);
/// status / type / search filters are hidden. Store scope is forced from the logged-in
/// user by <see cref="ReportListViewModel.EffectiveStoreId"/> and re-enforced server-side.
/// Gated by the same module as the GST Returns screen.
/// </summary>
public partial class GstReconciliationViewModel : ReportListViewModel
{
    private const string OutputTaxTitle = "Output Tax (Sales)";
    private const string InputTaxTitle = "Input Tax Credit (Purchases)";
    private const string NetPayableTitle = "Net GST Payable";
    private const string CarryForwardTitle = "ITC Carry-Forward";
    private const string PayableNote = "Outward tax less input tax credit";
    private const string CarryForwardNote = "Input credit exceeds output tax; carried to next period";

    private readonly IGstReconciliationService _service;

    public ObservableCollection<GstReconTile> Tiles { get; } = new();
    public ObservableCollection<GstReconRateRow> RateRows { get; } = new();
    public ObservableCollection<GstReconAnomaly> Anomalies { get; } = new();

    [ObservableProperty] private bool _hasRates;
    [ObservableProperty] private bool _hasAnomalies;
    [ObservableProperty] private bool _isCarryForward;
    [ObservableProperty] private string _netSplitText = string.Empty;
    [ObservableProperty] private string _periodText = string.Empty;

    protected override string ModuleKey => AppModules.GstReports;

    // GST is business-wide: no scope combo / list filters; store combo stays for super admin.
    public override bool ShowTypeFilters => false;
    public override bool ShowStatusFilter => false;
    public override bool ShowSearch => false;

    public GstReconciliationViewModel(
        IGstReconciliationService service,
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions,
        ITabularExportService exporter)
        : base(financialYearService, storeService, auth, permissions, exporter)
    {
        _service = service;
    }

    protected override async Task LoadAsync()
    {
        var result = await _service.GetReconciliationAsync(BuildQuery());
        Apply(result);
    }

    private void Apply(GstReconciliationReport r)
    {
        IsCarryForward = r.NetPayable.Total < 0;
        PeriodText = string.IsNullOrWhiteSpace(r.Period.From) ? string.Empty : $"{r.Period.From} to {r.Period.To}";
        NetSplitText = $"CGST {r.NetPayable.Cgst:N2}   |   SGST {r.NetPayable.Sgst:N2}   |   IGST {r.NetPayable.Igst:N2}";

        Tiles.Clear();
        Tiles.Add(new GstReconTile
        {
            Title = OutputTaxTitle,
            Amount = r.Outward.Total,
            Detail = SideDetail(r.Outward),
        });
        Tiles.Add(new GstReconTile
        {
            Title = InputTaxTitle,
            Amount = r.Inward.Total,
            Detail = SideDetail(r.Inward),
        });
        Tiles.Add(new GstReconTile
        {
            Title = IsCarryForward ? CarryForwardTitle : NetPayableTitle,
            Amount = Math.Abs(r.NetPayable.Total),
            Detail = NetSplitText,
            Note = IsCarryForward ? CarryForwardNote : PayableNote,
            IsHighlight = true,
        });

        RateRows.Clear();
        foreach (var row in r.ByRate.OrderBy(x => x.RatePercent)) RateRows.Add(row);
        HasRates = RateRows.Count > 0;

        Anomalies.Clear();
        foreach (var a in r.Anomalies.OrderBy(SeverityRank).ThenByDescending(x => x.Count)) Anomalies.Add(a);
        HasAnomalies = Anomalies.Count > 0;

        ResultTotal = r.NetPayable.Total;

        // Summary report — pagination is not used.
        TotalCount = RateRows.Count;
        TotalPages = 1;
        Page = 1;
    }

    private static string SideDetail(GstReconSide s) =>
        $"Taxable {s.TaxableValue:N2}  |  {s.InvoiceCount} invoice(s)";

    private static int SeverityRank(GstReconAnomaly a) => a.Severity switch
    {
        GstReconSeverity.High => 0,
        GstReconSeverity.Medium => 1,
        _ => 2,
    };

    // -- Export (Excel / PDF): rate-wise rows, summary tiles + anomalies as sections --
    private static readonly IReadOnlyList<ExportColumn> ExportCols = ExportColumnBuilder.For<GstReconRateRow>()
        .Decimal("Rate %", r => r.RatePercent)
        .Currency("Outward Taxable", r => r.OutwardTaxable, ExportTotal.Sum)
        .Currency("Outward Tax", r => r.OutwardTax, ExportTotal.Sum)
        .Currency("Inward Taxable", r => r.InwardTaxable, ExportTotal.Sum)
        .Currency("Inward Tax", r => r.InwardTax, ExportTotal.Sum)
        .Build();

    private IReadOnlyList<ExportSection> _exportSections = Array.Empty<ExportSection>();

    public override string ExportTitle => "GST Reconciliation";
    public override IReadOnlyList<ExportColumn> ExportColumns => ExportCols;
    public override IReadOnlyList<ExportSection> ExportSections() => _exportSections;

    protected override async Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct)
    {
        var r = await _service.GetReconciliationAsync(query);

        var sections = new List<ExportSection>
        {
            new("Summary", new List<(string, string)>
            {
                ("Output Tax", ExportFormatting.FormatInr(r.Outward.Total)),
                ("Input Tax Credit", ExportFormatting.FormatInr(r.Inward.Total)),
                (r.NetPayable.Total < 0 ? CarryForwardTitle : NetPayableTitle,
                    ExportFormatting.FormatInr(Math.Abs(r.NetPayable.Total))),
            }),
        };
        if (r.Anomalies.Count > 0)
            sections.Add(new ExportSection("Data Issues", r.Anomalies
                .Select(a => (a.Label, $"{a.SeverityText} | {a.Count} | {a.SampleRefsText}"))
                .ToList()));
        _exportSections = sections;

        var rows = r.ByRate.OrderBy(x => x.RatePercent).Cast<object>().ToList();
        return new ExportPage(rows, rows.Count);
    }
}
