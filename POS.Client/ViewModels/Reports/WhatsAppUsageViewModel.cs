using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// WhatsApp Messages — read-only usage screen for every ERP WhatsApp send path
/// (sale receipt, credit note, payment reminder, party statement, staff messages).
///
///   • KPI cards + day-wise table + per-template table: driven by the shared filter
///     bar (financial year, date range, scope). KPI totals are the sum of the days.
///   • Messages list: one row per message (time, template, recipient, bill, store,
///     status, reason, cost) with its own template / status / search filters and
///     the shared pagination bar.
///   • Templates &amp; pricing: the template catalogue, price card and status legend.
///
/// The ERP gets no billing feed from Meta, so cost is derived per message: each
/// message Meta accepted ("sent") × its category's fixed India rate.
/// </summary>
public partial class WhatsAppUsageViewModel : ReportListViewModel
{
    private readonly IWhatsAppUsageService _service;

    protected override string ModuleKey => AppModules.Sales;

    public override bool SupportsScope => true;
    public override bool ShowTypeFilters => false;
    public override bool ShowStatusFilter => false;
    // The messages list has its own search box (it does not filter the KPIs).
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
        foreach (var (label, value) in WhatsAppUsageConstants.TemplateFilters) MessageTypeOptions.Add(new FilterOption(label, value));
        foreach (var (label, value) in WhatsAppUsageConstants.StatusFilters) MessageStatusOptions.Add(new FilterOption(label, value));
        // No reload here: nothing has loaded yet (see ReloadMessagesFromFirstPage).
        SelectedMessageType = MessageTypeOptions[0];
        SelectedMessageStatus = MessageStatusOptions[0];
    }

    // ── Collections rendered by the view ──────────────────────────────────────
    private const string TotalRowLabel = "TOTAL";

    public ObservableCollection<WhatsAppMessageRow> Messages { get; } = new();
    /// <summary>Day rows, newest first, then a TOTAL row (table).</summary>
    public ObservableCollection<WhatsAppDailyRow> DailyRows { get; } = new();
    /// <summary>Day bars, oldest first (sparkline).</summary>
    public ObservableCollection<WhatsAppDayBar> DailyBars { get; } = new();
    public ObservableCollection<WhatsAppTemplateTotals> TemplateTotals { get; } = new();
    public ObservableCollection<WhatsAppTemplateDoc> Templates { get; } = new();
    public ObservableCollection<WhatsAppRateLine> RateLines { get; } = new();
    public ObservableCollection<WhatsAppDispatchStatusDoc> DispatchStatuses { get; } = new();
    public ObservableCollection<WhatsAppSkipReasonCount> SkipReasons { get; } = new();

    // ── Messages-list filters (list only) ─────────────────────────────────────
    public ObservableCollection<FilterOption> MessageTypeOptions { get; } = new();
    public ObservableCollection<FilterOption> MessageStatusOptions { get; } = new();
    [ObservableProperty] private FilterOption? _selectedMessageType;
    [ObservableProperty] private FilterOption? _selectedMessageStatus;
    [ObservableProperty] private string _messageSearch = string.Empty;

    partial void OnSelectedMessageTypeChanged(FilterOption? value) => ReloadMessagesFromFirstPage();
    partial void OnSelectedMessageStatusChanged(FilterOption? value) => ReloadMessagesFromFirstPage();

    // ── Integration status banner ─────────────────────────────────────────────
    [ObservableProperty] private string _integrationHeadline = string.Empty;
    [ObservableProperty] private bool _integrationIsActive;
    [ObservableProperty] private string _templateLanguage = string.Empty;

    // ── KPI strip (every template, for the filter) ────────────────────────────
    [ObservableProperty] private WhatsAppUsageTotals _totals = new();
    [ObservableProperty] private int _activeDays;
    [ObservableProperty] private decimal _averageCostPerDay;
    [ObservableProperty] private bool _hasDailyData;
    [ObservableProperty] private bool _hasMessages;

    // ── Rate card footnote ───────────────────────────────────────────────────
    [ObservableProperty] private string _rateCardCaption = string.Empty;
    [ObservableProperty] private string _rateCardNote = string.Empty;

    // ── Loading ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Filter state the KPI / day-wise figures were last loaded for. Paging the
    /// messages list (page 2+) with the same filters skips the summary reload.
    /// </summary>
    private string? _summaryKey;

    private WhatsAppMessageFilter CurrentMessageFilter() => new()
    {
        Type = SelectedMessageType?.Value,
        Status = SelectedMessageStatus?.Value,
        Search = MessageSearch,
    };

    private static string SummaryKeyOf(ReportQuery q) =>
        string.Join("|", q.From?.ToString("yyyyMMdd"), q.To?.ToString("yyyyMMdd"), q.Scope, q.StoreId, q.FinancialYearId);

    protected override async Task LoadAsync()
    {
        var query = BuildQuery();
        var key = SummaryKeyOf(query);
        var needSummary = Page <= 1 || key != _summaryKey;

        var summaryTask = needSummary ? _service.GetSummaryAsync(query) : null;
        var messagesTask = _service.GetMessagesAsync(query, CurrentMessageFilter());

        if (summaryTask != null)
        {
            ApplySummary(await summaryTask);
            _summaryKey = key;
        }
        ApplyMessages(await messagesTask);
    }

    /// <summary>Reloads only the messages list (its own filters changed), from page 1.</summary>
    [RelayCommand]
    private async Task SearchMessagesAsync()
    {
        Page = 1;
        SetBusy(true, "Loading…");
        try
        {
            ApplyMessages(await _service.GetMessagesAsync(BuildQuery(), CurrentMessageFilter()));
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
        finally
        {
            SetBusy(false, string.Empty);
            OnPropertyChanged(nameof(CanPrev));
            OnPropertyChanged(nameof(CanNext));
            OnPropertyChanged(nameof(PageInfo));
        }
    }

    [RelayCommand]
    private async Task ClearMessageFiltersAsync()
    {
        _suppressMessageReload = true;
        SelectedMessageType = MessageTypeOptions[0];
        SelectedMessageStatus = MessageStatusOptions[0];
        MessageSearch = string.Empty;
        _suppressMessageReload = false;
        await SearchMessagesAsync();
    }

    private bool _suppressMessageReload;

    private void ReloadMessagesFromFirstPage()
    {
        // Combos are seeded in the constructor and reset together by Clear: no reload then.
        if (_suppressMessageReload || _summaryKey == null) return;
        _ = SearchMessagesAsync();
    }

    private void ApplyMessages(PagedResponse<WhatsAppMessageRow> paged)
    {
        Messages.Clear();
        foreach (var m in paged.Items) Messages.Add(m);
        ApplyPaging(paged);
        HasMessages = Messages.Count > 0;
        ResultTotal = Messages.Sum(m => m.Cost);
    }

    private void ApplySummary(WhatsAppUsageSummary s)
    {
        IntegrationHeadline = s.Integration.Headline;
        IntegrationIsActive = s.Integration.IsActive;
        TemplateLanguage = s.Integration.TemplateLanguage;

        Totals = s.Totals;
        ActiveDays = s.Daily.Count;
        AverageCostPerDay = s.Daily.Count == 0 ? 0 : Math.Round(s.Totals.Cost / s.Daily.Count, 4);
        HasDailyData = s.Daily.Count > 0;

        DailyRows.Clear();
        foreach (var d in s.Daily.OrderByDescending(d => d.Date, StringComparer.Ordinal)) DailyRows.Add(d);
        if (s.Daily.Count > 0) DailyRows.Add(WhatsAppDailyRow.TotalOf(s.Totals, TotalRowLabel));

        DailyBars.Clear();
        foreach (var b in WhatsAppUsageBars.Build(s.Daily)) DailyBars.Add(b);

        TemplateTotals.Clear();
        foreach (var t in s.ByTemplate) TemplateTotals.Add(t);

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
    }

    // ── Export (Excel / PDF): messages table + KPI / day-wise / template sections ──

    private IReadOnlyList<ExportSection> _exportSections = Array.Empty<ExportSection>();

    private static readonly IReadOnlyList<ExportColumn> MessageColumns = ExportColumnBuilder.For<WhatsAppMessageRow>()
        .DateTime("Time", r => r.AtLocal)
        .Text("Template", r => r.Title)
        .Text("Template Name", r => r.TemplateName)
        .Text("Recipient", r => r.RecipientName)
        .Text("Mobile", r => r.Mobile)
        .Text("Bill / Ref", r => r.RefNo)
        .Text("Store", r => r.StoreName)
        .Text("Status", r => r.StatusLabel)
        .Text("Reason", r => r.Reason)
        .Currency("Cost", r => r.Cost, ExportTotal.Sum)
        .Build();

    public override string ExportTitle => "WhatsApp Messages Report";
    public override IReadOnlyList<ExportColumn> ExportColumns => MessageColumns;
    public override IReadOnlyList<ExportSection> ExportSections() => _exportSections;

    protected override async Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct)
    {
        if (query.Page <= 1)
            _exportSections = BuildExportSections(await _service.GetSummaryAsync(query));

        var paged = await _service.GetMessagesAsync(query, CurrentMessageFilter());
        return new ExportPage(paged.Items.Cast<object>().ToList(), paged.TotalCount);
    }

    private static IReadOnlyList<ExportSection> BuildExportSections(WhatsAppUsageSummary s)
    {
        var t = s.Totals;
        string Inr(decimal v) => ExportFormatting.FormatInr(v);

        var sections = new List<ExportSection>
        {
            new("Totals (all templates)", new List<(string, string)>
            {
                ("Cost", Inr(t.Cost)),
                ("Sent", t.Sent.ToString()),
                ("Pending", t.Pending.ToString()),
                ("Failed", t.Failed.ToString()),
                ("Skipped", t.Skipped.ToString()),
                ("Total messages", t.Total.ToString()),
                ("Send success", ExportFormatting.FormatCell(ExportCellKind.Percent, t.SendSuccessPercent)),
            }),
            new("Day-wise", s.Daily
                .OrderByDescending(d => d.Date, StringComparer.Ordinal)
                .Select(d => (d.DayLabel,
                    $"Sent {d.Sent} · Pending {d.Pending} · Failed {d.Failed} · Skipped {d.Skipped} · Total {d.Total} · {Inr(d.Cost)}"))
                .Append(("Total",
                    $"Sent {t.Sent} · Pending {t.Pending} · Failed {t.Failed} · Skipped {t.Skipped} · Total {t.Total} · {Inr(t.Cost)}"))
                .ToList()),
            new("By template", s.ByTemplate
                .Select(x => (x.Title,
                    $"Sent {x.Sent} · Failed {x.Failed} · Skipped {x.Skipped} · {Inr(x.Cost)} (₹{x.RatePerMessageInr:0.0000}/msg)"))
                .ToList()),
        };
        return sections;
    }
}
