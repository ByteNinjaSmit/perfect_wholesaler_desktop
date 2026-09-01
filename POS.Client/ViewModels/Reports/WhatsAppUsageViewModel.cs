using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// WhatsApp Messages — a read-only view of the ERP's send-only WhatsApp
/// integration: what template(s) it sends, why, to whom, with what data, the
/// rules that decide whether a bill earns a receipt, and how much has been spent
/// on it over the selected scope + date range.
///
/// The ERP sends exactly one template (the sale receipt). Meta bills per
/// conversation — a 24-hour session window — not per message, so spend is
/// derived by collapsing delivered receipts into (customer, 24-hour window)
/// conversations and pricing each at the fixed India UTILITY conversation rate.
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
        IPermissionService permissions)
        : base(financialYearService, storeService, auth, permissions)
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

    // ── Spend KPI strip (conversation-based) ──────────────────────────────────
    [ObservableProperty] private decimal _amountSpent;
    [ObservableProperty] private decimal _projectedSpend;
    [ObservableProperty] private decimal _perMessageEquivalent;
    [ObservableProperty] private decimal _conversationSaving;
    [ObservableProperty] private int _billableConversations;
    [ObservableProperty] private int _projectedConversations;
    [ObservableProperty] private decimal _messagesPerConversation;
    [ObservableProperty] private int _conversationCustomers;
    [ObservableProperty] private int _messagesSent;
    [ObservableProperty] private int _messagesPending;
    [ObservableProperty] private int _messagesFailed;
    [ObservableProperty] private int _messagesSkipped;
    [ObservableProperty] private int _totalBills;
    [ObservableProperty] private double _deliveryRatePercent;
    [ObservableProperty] private decimal _ratePerConversation;
    [ObservableProperty] private int _conversationWindowHours;
    [ObservableProperty] private string _billedCategory = string.Empty;
    [ObservableProperty] private bool _hasData;

    // ── Rate card footnote ───────────────────────────────────────────────────
    [ObservableProperty] private string _rateCardCaption = string.Empty;
    [ObservableProperty] private string _rateCardNote = string.Empty;

    protected override async Task LoadAsync()
    {
        var s = await _service.GetSummaryAsync(BuildQuery());

        IntegrationHeadline = s.Integration.Headline;
        IntegrationIsActive = s.Integration.IsActive;
        TemplateName = s.Integration.TemplateName;
        TemplateLanguage = s.Integration.TemplateLanguage;

        AmountSpent = s.Spend.SpentInr;
        ProjectedSpend = s.Spend.ProjectedInr;
        PerMessageEquivalent = s.Spend.IfPricedPerMessageInr;
        ConversationSaving = s.Spend.ConversationSavingInr;
        RatePerConversation = s.Spend.RatePerConversationInr;
        BilledCategory = s.Spend.Category;

        BillableConversations = s.Conversations.Billable;
        ProjectedConversations = s.Conversations.Projected;
        MessagesPerConversation = s.Conversations.MessagesPerConversation;
        ConversationCustomers = s.Conversations.Customers;

        MessagesSent = s.Counts.Sent;
        MessagesPending = s.Counts.Pending;
        MessagesFailed = s.Counts.Failed;
        MessagesSkipped = s.Counts.Skipped;
        TotalBills = s.Counts.TotalBills;
        DeliveryRatePercent = s.Counts.DeliveryRatePercent;

        ConversationWindowHours = s.RateCard.ConversationWindowHours;
        RateCardCaption = $"{s.RateCard.Region} · {s.RateCard.Currency} · {s.RateCard.PricingModel} · effective {s.RateCard.EffectiveFrom}";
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
        TotalCount = s.Conversations.Billable;
        TotalPages = 1;
        Page = 1;
    }
}
