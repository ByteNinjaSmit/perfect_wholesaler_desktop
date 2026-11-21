using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// WhatsApp Messages — a read-only view of the ERP's send-only WhatsApp
/// integration: what template(s) it sends, why, to whom, with what data, the
/// rules that decide whether a bill earns a receipt, and how much has been spent
/// on it over the selected scope + date range.
///
/// The ERP sends exactly one template (the sale receipt) and gets no billing
/// feed from Meta, so spend is derived: every delivered receipt is priced at the
/// fixed India per-message UTILITY rate.
///
/// Reuses the shared report filter bar (date range + financial year + store
/// scope). No status / type / search filters — there is nothing to filter.
/// </summary>
public partial class WhatsAppUsageViewModel : ReportListViewModel
{
    private readonly IWhatsAppUsageService _service;

    protected override string ModuleKey => AppModules.Sales;

    public override bool SupportsScope => true;
    public override bool ShowTypeFilters => false;
    public override bool ShowStatusFilter => false;
    public override bool ShowSearch => false;

    public WhatsAppUsageViewModel(
        IWhatsAppUsageService service,
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions,
        ITabularExportService exporter)
        : base(financialYearService, storeService, auth, permissions, exporter)
    {
        _service = service;
    }

    // ── Collections rendered by the view ──────────────────────────────────────
    public ObservableCollection<WhatsAppTemplateDoc> Templates { get; } = new();
    public ObservableCollection<WhatsAppRateLine> RateLines { get; } = new();
    public ObservableCollection<WhatsAppDispatchStatusDoc> DispatchStatuses { get; } = new();
    public ObservableCollection<WhatsAppSkipReasonCount> SkipReasons { get; } = new();

    // ── Integration status banner ─────────────────────────────────────────────
    [ObservableProperty] private string _integrationHeadline = string.Empty;
    [ObservableProperty] private bool _integrationIsActive;
    [ObservableProperty] private string _templateName = string.Empty;
    [ObservableProperty] private string _templateLanguage = string.Empty;

    // ── Spend KPI strip ──────────────────────────────────────────────────────
    [ObservableProperty] private decimal _amountSpent;
    [ObservableProperty] private decimal _projectedSpend;
    [ObservableProperty] private int _messagesSent;
    [ObservableProperty] private int _messagesPending;
    [ObservableProperty] private int _messagesFailed;
    [ObservableProperty] private int _messagesSkipped;
    [ObservableProperty] private int _totalBills;
    [ObservableProperty] private double _deliveryRatePercent;
    [ObservableProperty] private decimal _ratePerMessage;
    [ObservableProperty] private string _billedCategory = string.Empty;
    [ObservableProperty] private bool _hasData;

    // ── Rate card footnote ───────────────────────────────────────────────────
    [ObservableProperty] private string _rateCardCaption = string.Empty;
    [ObservableProperty] private string _rateCardNote = string.Empty;

    // -- Export (Excel / PDF): sections only, no row table --
    private IReadOnlyList<ExportSection> _exportSections = Array.Empty<ExportSection>();

    public override string ExportTitle => "WhatsApp Usage Report";
    public override IReadOnlyList<ExportSection> ExportSections() => _exportSections;

    protected override async Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct)
    {
        var s = await _service.GetSummaryAsync(query);
        var sections = new List<ExportSection>
        {
            new("Spend", new List<(string, string)>
            {
                ("Amount spent", ExportFormatting.FormatInr(s.Spend.SpentInr)),
                ("Projected spend", ExportFormatting.FormatInr(s.Spend.ProjectedInr)),
                ("Rate per message", ExportFormatting.FormatInr(s.Spend.RatePerMessageInr)),
                ("Billed category", s.Spend.Category),
            }),
            new("Receipts", new List<(string, string)>
            {
                ("Sent", s.Counts.Sent.ToString()),
                ("Pending", s.Counts.Pending.ToString()),
                ("Failed", s.Counts.Failed.ToString()),
                ("Skipped", s.Counts.Skipped.ToString()),
                ("Total bills", s.Counts.TotalBills.ToString()),
                ("Delivery rate", ExportFormatting.FormatCell(ExportCellKind.Percent, s.Counts.DeliveryRatePercent)),
            }),
        };
        if (s.SkipReasons.Count > 0)
            sections.Add(new ExportSection("Skip reasons", s.SkipReasons.Select(r => (r.Reason, r.Count.ToString())).ToList()));
        _exportSections = sections;
        return new ExportPage(Array.Empty<object>(), 0);
    }

    protected override async Task LoadAsync()
    {
        var s = await _service.GetSummaryAsync(BuildQuery());

        IntegrationHeadline = s.Integration.Headline;
        IntegrationIsActive = s.Integration.IsActive;
        TemplateName = s.Integration.TemplateName;
        TemplateLanguage = s.Integration.TemplateLanguage;

        AmountSpent = s.Spend.SpentInr;
        ProjectedSpend = s.Spend.ProjectedInr;
        RatePerMessage = s.Spend.RatePerMessageInr;
        BilledCategory = s.Spend.Category;

        MessagesSent = s.Counts.Sent;
        MessagesPending = s.Counts.Pending;
        MessagesFailed = s.Counts.Failed;
        MessagesSkipped = s.Counts.Skipped;
        TotalBills = s.Counts.TotalBills;
        DeliveryRatePercent = s.Counts.DeliveryRatePercent;

        RateCardCaption = $"{s.RateCard.Region} · {s.RateCard.Currency} · per message · effective {s.RateCard.EffectiveFrom}";
        RateCardNote = s.RateCard.Note;

        Templates.Clear();
        foreach (var t in s.Templates) Templates.Add(t);

        RateLines.Clear();
        foreach (var l in s.RateCard.Lines) RateLines.Add(l);

        DispatchStatuses.Clear();
        foreach (var d in s.DispatchStatuses) DispatchStatuses.Add(d);

        SkipReasons.Clear();
        foreach (var r in s.SkipReasons) SkipReasons.Add(r);

        HasData = s.Counts.TotalBills > 0;

        // Summary report — no pagination.
        ResultTotal = s.Spend.SpentInr;
        TotalCount = s.Counts.Sent;
        TotalPages = 1;
        Page = 1;
    }
}
