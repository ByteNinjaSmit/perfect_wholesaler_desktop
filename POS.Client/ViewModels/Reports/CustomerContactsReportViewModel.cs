using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Reports ▸ Customer Contacts. Every distinct customer mobile on sale bills in the chosen period / scope, with the
/// name, what they bought and owe, and actions: message them (one or the ticked ones), open their statement, copy.
/// Reuses the shared filter bar (FY + date range + single scope picker + search) and pagination.
/// Store-scoped users are locked to their own store (base class + server token scope).
/// Export carries every column; "Copy all" stays numbers only, one per line.
/// </summary>
public partial class CustomerContactsReportViewModel : ReportListViewModel
{
    private readonly ICustomerContactsReportService _report;
    private readonly IClipboardService _clipboard;
    private readonly IMessageDialogService _messages;
    private readonly IStatementNavigator _statements;
    // The ticked people, kept across pages and searches.
    private readonly List<CustomerContactRow> _selected = new();

    public ObservableCollection<CustomerContactRow> Rows { get; } = new();
    public ListLoadState State { get; }
    [ObservableProperty] private bool _hasRows;

    protected override string ModuleKey => AppModules.Sales;
    public override bool SupportsScope => true;
    public override bool ShowTypeFilters => false;
    public override bool ShowStatusFilter => false;
    public override bool SupportsCsvExport => true;
    public override string SearchCaption => "Name or mobile";
    public override int SearchMaxLength => CustomerContactsConstants.SearchMaxLength;
    /// <summary>The server field-picker export is the Sales module's registry — not this report.</summary>
    public override bool CanChooseFields => false;

    public CustomerContactsReportViewModel(
        ICustomerContactsReportService report,
        IClipboardService clipboard,
        IMessageDialogService messages,
        IStatementNavigator statements,
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions,
        ITabularExportService exporter)
        : base(financialYearService, storeService, auth, permissions, exporter)
    {
        _report = report;
        _clipboard = clipboard;
        _messages = messages;
        _statements = statements;
        State = new ListLoadState(RefreshAsync);
        _selectedSort = SortOptions[0];
        UpdateChips();
    }

    // ── Segment and sort ───────────────────────────────────────
    public ObservableCollection<ChoiceChip> Segments { get; } = new()
    {
        new(CustomerContactsConstants.SegmentAll, "All"),
        new(CustomerContactsConstants.SegmentDue, "With due"),
        new(CustomerContactsConstants.SegmentRepeat, "Repeat"),
        new(CustomerContactsConstants.SegmentInactive, "Not seen for 60 days"),
    };

    public IReadOnlyList<FilterOption> SortOptions { get; } = new FilterOption[]
    {
        new("Most recent", CustomerContactsConstants.SortRecent),
        new("Name", CustomerContactsConstants.SortName),
        new("Total bought", CustomerContactsConstants.SortAmount),
        new("Most bills", CustomerContactsConstants.SortBills),
    };

    private string _segment = CustomerContactsConstants.SegmentAll;
    private bool _resetting;

    [ObservableProperty] private FilterOption _selectedSort;

    partial void OnSelectedSortChanged(FilterOption value)
    {
        if (!_resetting) _ = ApplyFiltersAsync();
    }

    [RelayCommand]
    private Task SelectSegmentAsync(string? segment)
    {
        _segment = segment ?? CustomerContactsConstants.SegmentAll;
        UpdateChips();
        return ApplyFiltersAsync();
    }

    private void UpdateChips()
    {
        foreach (var chip in Segments) chip.IsActive = chip.Value == _segment;
    }

    protected override void ResetExtraFilters()
    {
        _resetting = true;
        _segment = CustomerContactsConstants.SegmentAll;
        SelectedSort = SortOptions[0];
        _resetting = false;
        UpdateChips();
    }

    // ── Figures ────────────────────────────────────────────────
    [ObservableProperty] private IReadOnlyList<StatTile> _tiles = Array.Empty<StatTile>();
    [ObservableProperty] private string _walkInText = string.Empty;

    /// <summary>False with an older server: it cannot filter by segment or sort, so those are hidden.</summary>
    [ObservableProperty] private bool _hasSegments;

    private void ShowFigures(CustomerContactsSummary? summary, int total)
    {
        HasSegments = summary != null;
        WalkInText = CustomerContactsConstants.WalkInText(summary?.WalkInBills ?? 0);
        StatTile Segment(string caption, int? count, string segment, string note = "", TileTone tone = TileTone.Plain,
            string? value = null) => new(caption, value ?? count?.ToString("N0", ExportFormatting.Indian) ?? SessionMoney.Blank)
        {
            Note = note,
            Tone = tone,
            Command = summary == null ? null : SelectSegmentCommand,
            Parameter = segment,
            IsActive = summary != null && _segment == segment,
        };
        Tiles = new[]
        {
            Segment("Customers", summary?.Contacts ?? total, CustomerContactsConstants.SegmentAll),
            Segment("Repeat (2+ bills)", summary?.Repeat, CustomerContactsConstants.SegmentRepeat),
            Segment("Not seen for 60 days", summary?.Inactive, CustomerContactsConstants.SegmentInactive),
            new StatTile("Total sales", summary == null ? SessionMoney.Blank : SessionMoney.Compact(summary.TotalAmount)),
            Segment("Due", null, CustomerContactsConstants.SegmentDue,
                summary?.DueCount is { } owing ? $"{owing:N0} customer(s)" : string.Empty,
                summary?.Due > 0 ? TileTone.Bad : TileTone.Plain,
                summary == null ? SessionMoney.Blank : SessionMoney.Compact(summary.Due)),
        };
    }

    // ── Load ───────────────────────────────────────────────────
    private ReportQuery ContactsQuery()
    {
        var query = BuildQuery();
        if (_segment != CustomerContactsConstants.SegmentAll) query.Segment = _segment;
        if (SelectedSort.Value != CustomerContactsConstants.SortRecent) query.Sort = SelectedSort.Value;
        return query;
    }

    protected override Task LoadAsync()
    {
        var query = ContactsQuery();
        return State.RunAsync(() => _report.GetContactsAsync(query), result => Show(result, query.PageSize), Clear,
            () => Rows.Count == 0);
    }

    private void Show(CustomerContactsResult result, int pageSize)
    {
        ClearRows();
        var offset = (Math.Max(1, result.Page) - 1) * Math.Max(1, pageSize);
        for (var i = 0; i < result.Rows.Count; i++)
        {
            var row = result.Rows[i];
            row.RowNumber = offset + i + 1;
            // Someone ticked earlier stays ticked, with the figures just read.
            var kept = _selected.FindIndex(s => s.Mobile == row.Mobile);
            if (kept >= 0)
            {
                _selected[kept] = row;
                row.IsSelected = true;
            }
            row.PropertyChanged += OnRowChanged;
            Rows.Add(row);
        }
        HasRows = Rows.Count > 0;

        TotalCount = result.Total;
        TotalPages = Math.Max(1, result.TotalPages);
        Page = result.Page <= 0 ? Page : result.Page;
        ResultTotal = result.Total;
        ShowFigures(result.Summary, result.Total);
        SelectionChanged();
    }

    private void ClearRows()
    {
        foreach (var row in Rows) row.PropertyChanged -= OnRowChanged;
        Rows.Clear();
        HasRows = false;
    }

    private void Clear()
    {
        ClearRows();
        TotalCount = 0;
        TotalPages = 1;
        Tiles = Array.Empty<StatTile>();
        WalkInText = string.Empty;
        SelectionChanged();
    }

    // ── Selection ──────────────────────────────────────────────
    public int SelectedCount => _selected.Count;
    public bool HasSelection => _selected.Count > 0;
    public string SelectedText => HasSelection ? $"{SelectedCount:N0} selected" : "Tick customers to message them";

    public bool AllOnPageSelected
    {
        get => Rows.Count > 0 && Rows.All(r => r.IsSelected);
        set { foreach (var row in Rows) row.IsSelected = value; }
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(CustomerContactRow.IsSelected) || sender is not CustomerContactRow row) return;
        _selected.RemoveAll(s => s.Mobile == row.Mobile);
        if (row.IsSelected) _selected.Add(row);
        SelectionChanged();
    }

    private void SelectionChanged()
    {
        OnPropertyChanged(nameof(SelectedCount));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(SelectedText));
        OnPropertyChanged(nameof(AllOnPageSelected));
        MessageSelectedCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void ClearSelection()
    {
        foreach (var row in Rows) row.IsSelected = false;
        _selected.Clear();
        SelectionChanged();
    }

    // ── Row actions ────────────────────────────────────────────
    public bool CanViewStatement => Permissions.CanRead(AppModules.Parties);

    [RelayCommand]
    private void Message(CustomerContactRow? row)
    {
        if (row != null) _messages.Show(new[] { row.ToRecipient() });
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void MessageSelected() => _messages.Show(_selected.Select(r => r.ToRecipient()).ToList());

    [RelayCommand]
    private void Statement(CustomerContactRow? row)
    {
        if (row is { HasCustomer: true } && CanViewStatement)
            _statements.OpenCustomer(row.CustomerId!, row.Name?.Trim() ?? row.Mobile, row.Mobile);
    }

    [RelayCommand]
    private void CopyNumber(CustomerContactRow? row)
    {
        if (row == null || !CanExport) return;
        if (_clipboard.TrySetText(row.Mobile)) StatusMessage = CustomerContactsConstants.CopiedOne(row.Mobile);
        else SetError(CustomerContactsConstants.CopyFailed);
    }

    // ── Export (Excel / PDF / CSV): every column ───────────────
    private static readonly IReadOnlyList<ExportColumn> ExportCols = ExportColumnBuilder.For<CustomerContactRow>()
        .Text("Name", r => r.Name)
        .Text("Mobile", r => r.Mobile)
        .Text("Last bill no", r => r.LastBillNo)
        .Date("Last bill date", r => r.LastSaleAt)
        .Integer("Bills", r => r.BillCount, ExportTotal.Sum)
        .Currency("Total bought", r => r.TotalAmount, ExportTotal.Sum)
        .Currency("Due", r => r.Due, ExportTotal.Sum)
        .Text("Store", r => r.StoreName)
        .Date("First bill date", r => r.FirstSaleAt)
        .Text("Last bill link", r => r.LastBillUrl)
        .Build();

    public override string ExportTitle => CustomerContactsConstants.Title;
    public override IReadOnlyList<ExportColumn> ExportColumns => ExportCols;

    // The export keeps the segment and sort of the screen at the moment it started.
    private ReportQuery? _exportFilters;

    public override void BeginExport()
    {
        base.BeginExport();
        _exportFilters = ContactsQuery();
    }

    protected override async Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct)
    {
        query.Segment = _exportFilters?.Segment;
        query.Sort = _exportFilters?.Sort;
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
