using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.Views.Reports;
using POS.Client.Views.Sales;
using POS.Client.Helpers.BillDetail;
using POS.Client.Views.Common.BillDetail;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Audit Log viewer screen. Displays immutable system activity logs with
/// filtering by date range, store, user, category, action, and entity type.
/// Detail pane displays before/after field changes and metadata.
/// </summary>
public partial class AuditLogViewModel : ReportListViewModel
{
    private readonly IAuditLogService _auditLogService;
    private readonly IUserService _userService;
    private readonly ISalesService _salesService;
    private readonly IPurchaseService _purchaseService;

    private AuditMetaResponse? _meta;
    private Dictionary<string, string>? _actionLabels;
    private bool _lookupsLoaded;

    public ObservableCollection<AuditLogListItem> Rows { get; } = new();

    [ObservableProperty] private AuditLogListItem? _selectedItem;
    [ObservableProperty] private AuditLogDetail? _selectedDetail;
    [ObservableProperty] private bool _isLoadingDetail;
    [ObservableProperty] private string _detailErrorMessage = string.Empty;

    public bool HasSelection => SelectedItem != null;
    public bool HasDetail => SelectedDetail != null;
    public bool HasChanges => SelectedDetail?.Changes != null && SelectedDetail.Changes.Count > 0;
    public bool HasNoChanges => !HasChanges;
    public bool HasReason => !string.IsNullOrWhiteSpace(SelectedDetail?.Reason);

    // ── Additional Filters ───────────────────────────────────────
    public ObservableCollection<AppUser> Users { get; } = new();
    [ObservableProperty] private AppUser? _selectedUser;

    public ObservableCollection<string> AuditCategories { get; } = new();
    [ObservableProperty] private string _selectedAuditCategory = "All Categories";

    public ObservableCollection<AuditMetaAction> Actions { get; } = new();
    [ObservableProperty] private AuditMetaAction? _selectedAction;

    public ObservableCollection<string> EntityTypes { get; } = new();
    [ObservableProperty] private string _selectedEntityType = "All Entities";

    // ── Quick-filter chips ───────────────────────────────────────
    public IReadOnlyList<AuditQuickFilter> QuickFilters => AuditQuickFilters.All;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ActiveQuickFilterText))] private AuditQuickFilter? _activeQuickFilter;
    public string ActiveQuickFilterText => ActiveQuickFilter == null ? string.Empty : $"Filter: {ActiveQuickFilter.Label} (click again to clear)";
    private bool _applyingChip;

    /// <summary>Toggles a chip: the chip replaces the category/action combos until cleared or a combo is used.</summary>
    [RelayCommand]
    private async Task ToggleQuickFilterAsync(AuditQuickFilter? chip)
    {
        if (chip == null) return;
        _applyingChip = true;
        try
        {
            ActiveQuickFilter = ReferenceEquals(ActiveQuickFilter, chip) ? null : chip;
            SelectedAuditCategory = "All Categories";
            RefreshActions();
        }
        finally { _applyingChip = false; }
        Page = 1;
        await ReloadAsync();
    }

    protected override string ModuleKey => AppModules.AuditLogs;

    // Audit logs do not use FY, BillType or Status filters
    public override bool ShowFinancialYearFilter => false;
    public override bool ShowTypeFilters => false;
    public override bool ShowStatusFilter => false;

    public override string ExportTitle => "Audit Log";

    public override IReadOnlyList<ExportColumn> ExportColumns { get; } = ExportColumnBuilder.For<AuditLogListItem>()
        .Text("Time (IST)", r => r.TimeDisplay)
        .Text("User", r => r.UserName)
        .Text("Role", r => r.UserRole)
        .Text("Store", r => r.StoreName)
        .Text("Category", r => r.Category)
        .Text("Action", r => r.ActionLabel)
        .Text("Entity", r => r.EntityType)
        .Text("Ref No", r => r.RefNo)
        .Currency("Amount", r => r.Amount, ExportTotal.Sum)
        .Text("Summary", r => r.Summary)
        .Text("Reason", r => r.Reason)
        .Build();

    public AuditLogViewModel(
        IAuditLogService auditLogService,
        IUserService userService,
        ISalesService salesService,
        IPurchaseService purchaseService,
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions,
        ITabularExportService exporter)
        : base(financialYearService, storeService, auth, permissions, exporter)
    {
        _auditLogService = auditLogService;
        _userService = userService;
        _salesService = salesService;
        _purchaseService = purchaseService;

        // Default to last 7 days per spec
        DateFrom = POS.Client.Helpers.IstDateTime.Today.AddDays(-7);
        DateTo = POS.Client.Helpers.IstDateTime.Today;
    }

    private async Task LoadLookupsAsync()
    {
        if (_lookupsLoaded) return;
        try
        {
            _meta = await _auditLogService.GetMetaAsync();
            if (_meta != null)
            {
                AuditCategories.Clear();
                AuditCategories.Add("All Categories");
                foreach (var c in _meta.Categories) AuditCategories.Add(c);
                SelectedAuditCategory = "All Categories";

                EntityTypes.Clear();
                EntityTypes.Add("All Entities");
                foreach (var et in _meta.EntityTypes) EntityTypes.Add(et);
                SelectedEntityType = "All Entities";

                RefreshActions();
            }

            var usersPaged = await _userService.GetPagedAsync(1, 200, isActive: true);
            Users.Clear();
            Users.Add(new AppUser { Id = string.Empty, Name = "All Users" });
            foreach (var u in usersPaged.Items) Users.Add(u);
            SelectedUser = Users.FirstOrDefault();

            _lookupsLoaded = true;
        }
        catch (Exception ex)
        {
            SetError($"Failed to load audit metadata: {ex.Message}");
        }
    }

    partial void OnSelectedAuditCategoryChanged(string value)
    {
        // Picking a category by hand overrides an active chip.
        if (!_applyingChip && value != "All Categories") ActiveQuickFilter = null;
        RefreshActions();
    }

    private void RefreshActions()
    {
        Actions.Clear();
        Actions.Add(new AuditMetaAction { Value = string.Empty, Label = "All Actions" });
        if (_meta != null)
        {
            var isAll = string.IsNullOrEmpty(SelectedAuditCategory) || SelectedAuditCategory == "All Categories";
            foreach (var a in _meta.Actions)
            {
                if (isAll || string.Equals(a.Category, SelectedAuditCategory, StringComparison.OrdinalIgnoreCase))
                {
                    Actions.Add(a);
                }
            }
        }
        SelectedAction = Actions.FirstOrDefault();
    }

    partial void OnSelectedItemChanged(AuditLogListItem? value)
    {
        OnPropertyChanged(nameof(HasSelection));
        if (value == null || string.IsNullOrEmpty(value.Id))
        {
            SelectedDetail = null;
            return;
        }
        _ = LoadDetailAsync(value.Id);
    }

    partial void OnSelectedDetailChanged(AuditLogDetail? value)
    {
        OnPropertyChanged(nameof(HasDetail));
        OnPropertyChanged(nameof(HasChanges));
        OnPropertyChanged(nameof(HasNoChanges));
        OnPropertyChanged(nameof(HasReason));
    }

    private async Task LoadDetailAsync(string id)
    {
        IsLoadingDetail = true;
        DetailErrorMessage = string.Empty;
        try
        {
            var detail = await _auditLogService.GetByIdAsync(id);
            if (detail != null) detail.ActionLabel = ResolveActionLabel(detail.Action);
            SelectedDetail = detail;
        }
        catch (Exception ex)
        {
            DetailErrorMessage = $"Failed to load detail: {ex.Message}";
            SelectedDetail = null;
        }
        finally
        {
            IsLoadingDetail = false;
        }
    }

    protected override async Task LoadAsync()
    {
        if (!_lookupsLoaded) await LoadLookupsAsync();

        var query = new AuditLogQuery
        {
            From = DateFrom,
            To = DateTo,
            StoreId = EffectiveStoreId,
            UserId = string.IsNullOrEmpty(SelectedUser?.Id) ? null : SelectedUser!.Id,
            Category = AuditQuickFilters.ResolveCategory(ActiveQuickFilter, SelectedAuditCategory),
            Action = string.IsNullOrEmpty(SelectedAction?.Value) ? null : SelectedAction!.Value,
            EntityType = (string.IsNullOrEmpty(SelectedEntityType) || SelectedEntityType == "All Entities") ? null : SelectedEntityType,
            Search = string.IsNullOrWhiteSpace(SearchText) ? null : SearchText.Trim(),
            Page = Page,
            Limit = PageSize,
            Sort = "occurredAt:desc",
        };

        var paged = await _auditLogService.ListAsync(query);
        Rows.Clear();
        foreach (var item in paged.Items)
        {
            item.StoreName = ResolveStoreName(item.StoreId);
            item.ActionLabel = ResolveActionLabel(item.Action);
            Rows.Add(item);
        }

        ResultTotal = Rows.Sum(r => r.Amount ?? 0);
        ApplyPaging(paged);

        // Select the first row if none selected
        if (SelectedItem == null && Rows.Count > 0)
        {
            SelectedItem = Rows[0];
        }
        else if (Rows.Count == 0)
        {
            SelectedItem = null;
        }
    }

    /// <summary>Server meta label for an action enum; the humanized enum when meta is missing.</summary>
    private string ResolveActionLabel(string action)
    {
        if (_actionLabels == null && _meta != null)
            _actionLabels = _meta.Actions
                .Where(a => !string.IsNullOrWhiteSpace(a.Value) && !string.IsNullOrWhiteSpace(a.Label))
                .GroupBy(a => a.Value, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().Label, StringComparer.OrdinalIgnoreCase);
        return _actionLabels != null && _actionLabels.TryGetValue(action ?? string.Empty, out var label)
            ? label
            : TextHumanizer.Humanize(action);
    }

    private string ResolveStoreName(string? storeId)
    {
        if (string.IsNullOrWhiteSpace(storeId)) return "Company / Central";
        return StoreNames.TryGetValue(storeId, out var name) ? name : storeId;
    }

    protected override async Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct)
    {
        var auditQuery = new AuditLogQuery
        {
            From = query.From,
            To = query.To,
            StoreId = query.StoreId,
            UserId = string.IsNullOrEmpty(SelectedUser?.Id) ? null : SelectedUser!.Id,
            Category = AuditQuickFilters.ResolveCategory(ActiveQuickFilter, SelectedAuditCategory),
            Action = string.IsNullOrEmpty(SelectedAction?.Value) ? null : SelectedAction!.Value,
            EntityType = (string.IsNullOrEmpty(SelectedEntityType) || SelectedEntityType == "All Entities") ? null : SelectedEntityType,
            Search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(),
            Page = query.Page,
            Limit = query.PageSize,
            Sort = "occurredAt:desc",
        };

        var paged = await _auditLogService.ListAsync(auditQuery);
        foreach (var item in paged.Items)
        {
            item.StoreName = ResolveStoreName(item.StoreId);
            item.ActionLabel = ResolveActionLabel(item.Action);
        }
        return new ExportPage(paged.Items.Cast<object>().ToList(), paged.TotalCount);
    }

    [RelayCommand]
    private async Task ViewSelectedAsync()
    {
        if (SelectedItem == null || string.IsNullOrEmpty(SelectedItem.Entity.Id)) return;

        var entityType = SelectedItem.Entity.Type?.ToLowerInvariant();
        var entityId = SelectedItem.Entity.Id;

        SetBusy(true, "Opening record…");
        try
        {
            if (entityType == "sale" && Permissions.HasModule(AppModules.Sales))
            {
                var detail = await _salesService.GetDetailAsync(entityId);
                if (detail != null)
                {
                    new SaleViewWindow(detail) { Owner = Application.Current.MainWindow }.ShowDialog();
                }
            }
            else if (entityType == "purchase" && Permissions.CanSeeSuppliers && Permissions.HasModule(AppModules.Purchases))
            {
                var invoice = await _purchaseService.GetByIdAsync(entityId);
                if (invoice != null)
                {
                    new PurchaseViewWindow(invoice) { Owner = Application.Current.MainWindow }.ShowDialog();
                }
            }
            else if (entityType == "sale_return" && Permissions.HasModule(AppModules.Returns))
            {
                var detail = await _salesService.GetSaleReturnByIdAsync(entityId);
                if (detail != null)
                {
                    BillDetailWindow.ShowModal(SaleReturnBillDetailMapper.From(detail), Application.Current.MainWindow);
                }
            }
        }
        catch (Exception ex)
        {
            SetError($"Could not open entity: {ex.Message}");
        }
        finally
        {
            SetBusy(false, string.Empty);
        }
    }
}
