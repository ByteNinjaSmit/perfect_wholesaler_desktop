using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ClosedXML.Excel;
using Microsoft.Win32;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.Views.Reports;
using POS.Client.Views.Sales;

namespace POS.Client.ViewModels.Reports;

public sealed class GstScopeOption
{
    public string Label { get; init; } = string.Empty;
    public string GstinScope { get; init; } = "business"; // "business" | "store"
    public string? StoreId { get; init; }
    public bool IsFiling { get; init; }

    public override string ToString() => Label;
}

public sealed class GstTableOption
{
    public string Key { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;

    public override string ToString() => Label;
}

/// <summary>
/// GST Returns view model (GSTR-1, GSTR-3B, HSN, E-Way bills, and validation warnings).
/// Replaces standard date filter with FY / period selection and provides JSON/Excel/CSV exports.
/// </summary>
public partial class GstReportViewModel : ReportListViewModel
{
    private readonly IGstReportService _gstService;
    private readonly ISalesService _salesService;
    private readonly IPurchaseService _purchaseService;
    private readonly IStoreService _storeService;
    private bool _lookupsLoaded;

    protected override string ModuleKey => AppModules.GstReports;
    public override bool ShowStatusFilter => false;
    public override bool ShowTypeFilters => false;
    public override bool ShowCategoryFilter => false;
    public override bool ShowStockStatusFilter => false;
    public override bool ShowFinancialYearFilter => true;

    // ── Period & Scope Selection ─────────────────────────────────────
    public ObservableCollection<GstScopeOption> ScopeChoices { get; } = new();
    [ObservableProperty] private GstScopeOption? _selectedScopeChoice;

    [ObservableProperty] private string _selectedPeriodType = "month"; // "month" | "quarter"
    public ObservableCollection<GstPeriodItem> AllPeriods { get; } = new();
    public ObservableCollection<GstPeriodItem> FilteredPeriods { get; } = new();
    [ObservableProperty] private GstPeriodItem? _selectedPeriod;

    // ── Metadata & Status ─────────────────────────────────────────────
    [ObservableProperty] private GstReportMeta? _meta;
    [ObservableProperty] private GstReconciliation? _reconciliation;

    public bool IsFilingScope => Meta?.IsFilingScope ?? false;
    public string FilingBadgeText => IsFilingScope ? "✓ Filing Scope" : "🔍 Analysis Only";
    public string FilingBadgeForeground => IsFilingScope ? "#166534" : "#92400E";
    public string FilingBadgeBackground => IsFilingScope ? "#DCFCE7" : "#FEF3C7";

    // ── Tabs ──────────────────────────────────────────────────────────
    [ObservableProperty] private int _selectedTabIndex;

    // ── Tab 0: GSTR-1 ─────────────────────────────────────────────────
    [ObservableProperty] private Gstr1TableTotals _tableTotals = new();

    public ObservableCollection<GstTableOption> TableOptions { get; } = new()
    {
        new() { Key = "b2b", Label = "B2B (Taxable invoices to registered persons)" },
        new() { Key = "b2cl", Label = "B2CL (Large invoices > ₹1L inter-state)" },
        new() { Key = "b2cs", Label = "B2CS (Other unregistered supplies)" },
        new() { Key = "cdnr", Label = "CDNR (Credit/Debit notes to registered)" },
        new() { Key = "cdnur", Label = "CDNUR (Credit/Debit notes to unregistered)" },
        new() { Key = "exemp", Label = "Nil / Exempt (Table 8)" },
        new() { Key = "docs", Label = "Docs Issued (Table 13)" },
    };
    [ObservableProperty] private GstTableOption? _selectedTableOption;

    public ObservableCollection<GstB2bRow> B2bRows { get; } = new();
    public ObservableCollection<GstB2clRow> B2clRows { get; } = new();
    public ObservableCollection<GstB2csRow> B2csRows { get; } = new();
    public ObservableCollection<GstCdnrRow> CdnrRows { get; } = new();
    public ObservableCollection<GstCdnurRow> CdnurRows { get; } = new();
    public ObservableCollection<GstNilRow> NilRows { get; } = new();
    public ObservableCollection<DocsIssuedRow> DocsRows { get; } = new();

    [ObservableProperty] private int _tablePage = 1;
    [ObservableProperty] private int _tableTotalPages = 1;
    [ObservableProperty] private int _tableTotalCount;
    [ObservableProperty] private bool _hasTableNext;
    [ObservableProperty] private bool _hasTablePrev;

    public bool IsB2bVisible => SelectedTableOption?.Key == "b2b";
    public bool IsB2clVisible => SelectedTableOption?.Key == "b2cl";
    public bool IsB2csVisible => SelectedTableOption?.Key == "b2cs";
    public bool IsCdnrVisible => SelectedTableOption?.Key == "cdnr";
    public bool IsCdnurVisible => SelectedTableOption?.Key == "cdnur";
    public bool IsNilVisible => SelectedTableOption?.Key == "exemp";
    public bool IsDocsVisible => SelectedTableOption?.Key == "docs";

    // ── Tab 1: GSTR-3B ────────────────────────────────────────────────
    [ObservableProperty] private Gstr3bReport? _gstr3b;
    public ObservableCollection<Gstr3bPosRow> Section32Rows { get; } = new();

    // ── Tab 2: HSN Summary ────────────────────────────────────────────
    [ObservableProperty] private string _hsnKind = "sales"; // "sales" | "purchases"
    public ObservableCollection<HsnRow> HsnRows { get; } = new();

    [ObservableProperty] private int _hsnPage = 1;
    [ObservableProperty] private int _hsnTotalPages = 1;
    [ObservableProperty] private int _hsnTotalCount;
    [ObservableProperty] private bool _hasHsnNext;
    [ObservableProperty] private bool _hasHsnPrev;

    // ── Tab 3: E-Way Bills ────────────────────────────────────────────
    [ObservableProperty] private decimal _ewayMinValue = 50000;
    public ObservableCollection<EwayCandidate> EwayCandidates { get; } = new();

    [ObservableProperty] private int _ewayPage = 1;
    [ObservableProperty] private int _ewayTotalPages = 1;
    [ObservableProperty] private int _ewayTotalCount;
    [ObservableProperty] private bool _hasEwayNext;
    [ObservableProperty] private bool _hasEwayPrev;
    [ObservableProperty] private bool _isAllEwaySelected;

    // Transport defaults form
    [ObservableProperty] private string _transporterId = string.Empty;
    [ObservableProperty] private string _transporterName = string.Empty;
    [ObservableProperty] private string _transMode = "1"; // 1=Road, 2=Rail, 3=Air, 4=Ship
    [ObservableProperty] private decimal _transDistance;
    [ObservableProperty] private string _vehicleNo = string.Empty;
    [ObservableProperty] private string _vehicleType = "R"; // R=Regular, O=Over-dimensional

    public IReadOnlyList<FilterOption> TransModeOptions { get; } = new FilterOption[]
    {
        new("Road", "1"), new("Rail", "2"), new("Air", "3"), new("Ship", "4"),
    };

    public IReadOnlyList<FilterOption> VehicleTypeOptions { get; } = new FilterOption[]
    {
        new("Regular", "R"), new("Over-dimensional Cargo", "O"),
    };

    // ── Warnings Drawer ───────────────────────────────────────────────
    [ObservableProperty] private bool _isWarningsDrawerOpen;
    [ObservableProperty] private GstWarningCounts _warningCounts = new();

    public ObservableCollection<FilterOption> WarningSeverityOptions { get; } = new()
    {
        new("All Severities", "all"),
        new("Errors only", "error"),
        new("Warnings only", "warning"),
        new("Info only", "info"),
    };
    [ObservableProperty] private FilterOption? _selectedWarningSeverity;

    public ObservableCollection<GstWarning> Warnings { get; } = new();
    [ObservableProperty] private GstWarning? _selectedWarning;

    public bool HasErrors => WarningCounts.Error > 0;
    public bool HasWarnings => WarningCounts.Warning > 0;
    public bool HasInfo => WarningCounts.Info > 0;

    public GstReportViewModel(
        IGstReportService gstService,
        ISalesService salesService,
        IPurchaseService purchaseService,
        IStoreService storeService,
        IFinancialYearService financialYearService,
        IAuthService auth,
        IPermissionService permissions,
        ITabularExportService exporter)
        : base(financialYearService, storeService, auth, permissions, exporter)
    {
        _gstService = gstService;
        _salesService = salesService;
        _purchaseService = purchaseService;
        _storeService = storeService;

        _selectedTableOption = TableOptions[0];
        _selectedWarningSeverity = WarningSeverityOptions[0];
    }

    private GstQuery BuildGstQuery()
    {
        return new GstQuery
        {
            PeriodType = SelectedPeriodType,
            Period = SelectedPeriod?.Period ?? string.Empty,
            GstinScope = SelectedScopeChoice?.GstinScope ?? "business",
            StoreId = SelectedScopeChoice?.StoreId,
            Fy = SelectedFinancialYear?.Id,
        };
    }

    private async Task EnsureLookupsLoadedAsync()
    {
        if (_lookupsLoaded) return;

        // 1. Load Scope Choices
        ScopeChoices.Clear();
        if (Permissions.IsSuperAdmin)
        {
            ScopeChoices.Add(new GstScopeOption
            {
                Label = "🏢 Business GSTIN (Consolidated)",
                GstinScope = "business",
                StoreId = null,
                IsFiling = true,
            });

            try
            {
                var stores = await _storeService.GetAllAsync();
                foreach (var s in stores)
                {
                    if (s.IsFranchise && !string.IsNullOrWhiteSpace(s.Gstin))
                    {
                        ScopeChoices.Add(new GstScopeOption
                        {
                            Label = $"🏪 {s.Name} (GSTIN: {s.Gstin})",
                            GstinScope = "store",
                            StoreId = s.Id,
                            IsFiling = true,
                        });
                    }
                    else
                    {
                        ScopeChoices.Add(new GstScopeOption
                        {
                            Label = $"🔍 Analysis: {s.Name}",
                            GstinScope = "store",
                            StoreId = s.Id,
                            IsFiling = false,
                        });
                    }
                }
            }
            catch { /* fallback to business only */ }
        }
        else
        {
            var myStoreId = Auth.CurrentUser?.StoreId;
            var myStoreName = Auth.CurrentUser?.StoreName ?? "Your Store";
            ScopeChoices.Add(new GstScopeOption
            {
                Label = $"🔍 Analysis: {myStoreName}",
                GstinScope = "store",
                StoreId = myStoreId,
                IsFiling = false,
            });
        }
        SelectedScopeChoice = ScopeChoices.FirstOrDefault();

        // 2. Load Periods for selected FY
        await LoadPeriodsAsync();

        _lookupsLoaded = true;
    }

    private async Task LoadPeriodsAsync()
    {
        try
        {
            var fy = SelectedFinancialYear?.Id;
            var periods = await _gstService.GetPeriodsAsync(fy);
            AllPeriods.Clear();
            foreach (var p in periods) AllPeriods.Add(p);
            RefreshFilteredPeriods();
        }
        catch (Exception ex)
        {
            SetError($"Failed to load GST periods: {ex.Message}");
        }
    }

    private void RefreshFilteredPeriods()
    {
        FilteredPeriods.Clear();
        foreach (var p in AllPeriods)
        {
            if (string.Equals(p.PeriodType, SelectedPeriodType, StringComparison.OrdinalIgnoreCase))
            {
                FilteredPeriods.Add(p);
            }
        }
        SelectedPeriod = FilteredPeriods.FirstOrDefault();
    }

    partial void OnSelectedPeriodTypeChanged(string value) => RefreshFilteredPeriods();

    partial void OnSelectedTableOptionChanged(GstTableOption? value)
    {
        OnPropertyChanged(nameof(IsB2bVisible));
        OnPropertyChanged(nameof(IsB2clVisible));
        OnPropertyChanged(nameof(IsB2csVisible));
        OnPropertyChanged(nameof(IsCdnrVisible));
        OnPropertyChanged(nameof(IsCdnurVisible));
        OnPropertyChanged(nameof(IsNilVisible));
        OnPropertyChanged(nameof(IsDocsVisible));

        TablePage = 1;
        _ = LoadSelectedTableDataAsync();
    }

    partial void OnSelectedTabIndexChanged(int value)
    {
        _ = LoadActiveTabContentAsync();
    }

    partial void OnSelectedWarningSeverityChanged(FilterOption? value)
    {
        _ = LoadWarningsAsync();
    }

    partial void OnHsnKindChanged(string value)
    {
        HsnPage = 1;
        _ = LoadHsnDataAsync();
    }

    protected override async Task LoadAsync()
    {
        await EnsureLookupsLoadedAsync();
        if (SelectedPeriod == null) return;

        var query = BuildGstQuery();
        SetBusy(true, "Computing GST summaries…");
        try
        {
            var summary = await _gstService.GetSummaryAsync(query);
            if (summary != null)
            {
                Meta = summary.Meta;
                TableTotals = summary.Tables;
                WarningCounts = summary.WarningCounts;
                Reconciliation = summary.Reconciliation;

                OnPropertyChanged(nameof(IsFilingScope));
                OnPropertyChanged(nameof(FilingBadgeText));
                OnPropertyChanged(nameof(FilingBadgeForeground));
                OnPropertyChanged(nameof(FilingBadgeBackground));
                OnPropertyChanged(nameof(HasErrors));
                OnPropertyChanged(nameof(HasWarnings));
                OnPropertyChanged(nameof(HasInfo));
            }

            await LoadActiveTabContentAsync();
            await LoadWarningsAsync();
            SetBusy(false, string.Empty);
        }
        catch (Exception ex)
        {
            SetError($"GST Computation error: {ex.Message}");
        }
        finally
        {
            SetBusy(false, StatusMessage);
        }
    }

    private async Task LoadActiveTabContentAsync()
    {
        switch (SelectedTabIndex)
        {
            case 0:
                await LoadSelectedTableDataAsync();
                break;
            case 1:
                await LoadGstr3bDataAsync();
                break;
            case 2:
                await LoadHsnDataAsync();
                break;
            case 3:
                await LoadEwayDataAsync();
                break;
        }
    }

    private async Task LoadSelectedTableDataAsync()
    {
        if (SelectedPeriod == null || SelectedTableOption == null) return;
        var tableKey = SelectedTableOption.Key;
        var query = BuildGstQuery();

        try
        {
            switch (tableKey)
            {
                case "b2b":
                    var b2bRes = await _gstService.GetTableAsync<GstB2bRow>("b2b", query, TablePage, PageSize);
                    B2bRows.Clear();
                    if (b2bRes?.Data != null) foreach (var r in b2bRes.Data) B2bRows.Add(r);
                    UpdateTablePagination(b2bRes?.Pagination);
                    break;
                case "b2cl":
                    var b2clRes = await _gstService.GetTableAsync<GstB2clRow>("b2cl", query, TablePage, PageSize);
                    B2clRows.Clear();
                    if (b2clRes?.Data != null) foreach (var r in b2clRes.Data) B2clRows.Add(r);
                    UpdateTablePagination(b2clRes?.Pagination);
                    break;
                case "b2cs":
                    var b2csRes = await _gstService.GetTableAsync<GstB2csRow>("b2cs", query, TablePage, PageSize);
                    B2csRows.Clear();
                    if (b2csRes?.Data != null) foreach (var r in b2csRes.Data) B2csRows.Add(r);
                    UpdateTablePagination(b2csRes?.Pagination);
                    break;
                case "cdnr":
                    var cdnrRes = await _gstService.GetTableAsync<GstCdnrRow>("cdnr", query, TablePage, PageSize);
                    CdnrRows.Clear();
                    if (cdnrRes?.Data != null) foreach (var r in cdnrRes.Data) CdnrRows.Add(r);
                    UpdateTablePagination(cdnrRes?.Pagination);
                    break;
                case "cdnur":
                    var cdnurRes = await _gstService.GetTableAsync<GstCdnurRow>("cdnur", query, TablePage, PageSize);
                    CdnurRows.Clear();
                    if (cdnurRes?.Data != null) foreach (var r in cdnurRes.Data) CdnurRows.Add(r);
                    UpdateTablePagination(cdnurRes?.Pagination);
                    break;
                case "exemp":
                    var nilRes = await _gstService.GetTableAsync<GstNilRow>("exemp", query, TablePage, PageSize);
                    NilRows.Clear();
                    if (nilRes?.Data != null) foreach (var r in nilRes.Data) NilRows.Add(r);
                    UpdateTablePagination(nilRes?.Pagination);
                    break;
                case "docs":
                    var docsRes = await _gstService.GetTableAsync<DocsIssuedRow>("docs", query, TablePage, PageSize);
                    DocsRows.Clear();
                    if (docsRes?.Data != null) foreach (var r in docsRes.Data) DocsRows.Add(r);
                    UpdateTablePagination(docsRes?.Pagination);
                    break;
            }
        }
        catch (Exception ex)
        {
            SetError($"Error loading table {tableKey}: {ex.Message}");
        }
    }

    private void UpdateTablePagination(PaginationMeta? meta)
    {
        if (meta == null) return;
        TablePage = meta.Page;
        TableTotalCount = meta.Total;
        TableTotalPages = Math.Max(1, meta.TotalPages);
        HasTableNext = meta.HasNext;
        HasTablePrev = meta.HasPrev;
    }

    private async Task LoadGstr3bDataAsync()
    {
        if (SelectedPeriod == null) return;
        try
        {
            Gstr3b = await _gstService.GetGstr3bAsync(BuildGstQuery());
            Section32Rows.Clear();
            if (Gstr3b?.Sections.Section32 != null)
            {
                foreach (var r in Gstr3b.Sections.Section32) Section32Rows.Add(r);
            }
        }
        catch (Exception ex)
        {
            SetError($"Error loading GSTR-3B: {ex.Message}");
        }
    }

    private async Task LoadHsnDataAsync()
    {
        if (SelectedPeriod == null) return;
        try
        {
            var res = await _gstService.GetHsnAsync(HsnKind, BuildGstQuery(), HsnPage, PageSize);
            HsnRows.Clear();
            if (res?.Data != null) foreach (var r in res.Data) HsnRows.Add(r);
            if (res?.Pagination != null)
            {
                HsnPage = res.Pagination.Page;
                HsnTotalCount = res.Pagination.Total;
                HsnTotalPages = Math.Max(1, res.Pagination.TotalPages);
                HasHsnNext = res.Pagination.HasNext;
                HasHsnPrev = res.Pagination.HasPrev;
            }
        }
        catch (Exception ex)
        {
            SetError($"Error loading HSN: {ex.Message}");
        }
    }

    private async Task LoadEwayDataAsync()
    {
        if (SelectedPeriod == null) return;
        try
        {
            var res = await _gstService.GetEwayCandidatesAsync(BuildGstQuery(), EwayMinValue, EwayPage, PageSize);
            EwayCandidates.Clear();
            if (res?.Data != null) foreach (var r in res.Data) EwayCandidates.Add(r);
            if (res?.Pagination != null)
            {
                EwayPage = res.Pagination.Page;
                EwayTotalCount = res.Pagination.Total;
                EwayTotalPages = Math.Max(1, res.Pagination.TotalPages);
                HasEwayNext = res.Pagination.HasNext;
                HasEwayPrev = res.Pagination.HasPrev;
            }
            IsAllEwaySelected = false;
        }
        catch (Exception ex)
        {
            SetError($"Error loading E-way candidates: {ex.Message}");
        }
    }

    private async Task LoadWarningsAsync()
    {
        if (SelectedPeriod == null) return;
        try
        {
            var severity = SelectedWarningSeverity?.Value;
            var res = await _gstService.GetWarningsAsync(BuildGstQuery(), severity, 1, 200);
            Warnings.Clear();
            if (res?.Data != null) foreach (var w in res.Data) Warnings.Add(w);
            if (res?.Counts != null)
            {
                WarningCounts = res.Counts;
                OnPropertyChanged(nameof(HasErrors));
                OnPropertyChanged(nameof(HasWarnings));
                OnPropertyChanged(nameof(HasInfo));
            }
        }
        catch (Exception ex)
        {
            SetError($"Error loading warnings: {ex.Message}");
        }
    }

    // ── Table Pagination Commands ─────────────────────────────────────
    [RelayCommand]
    private async Task TablePrevPageAsync()
    {
        if (!HasTablePrev) return;
        TablePage--;
        await LoadSelectedTableDataAsync();
    }

    [RelayCommand]
    private async Task TableNextPageAsync()
    {
        if (!HasTableNext) return;
        TablePage++;
        await LoadSelectedTableDataAsync();
    }

    // ── HSN Pagination Commands ───────────────────────────────────────
    [RelayCommand]
    private async Task HsnPrevPageAsync()
    {
        if (!HasHsnPrev) return;
        HsnPage--;
        await LoadHsnDataAsync();
    }

    [RelayCommand]
    private async Task HsnNextPageAsync()
    {
        if (!HasHsnNext) return;
        HsnPage++;
        await LoadHsnDataAsync();
    }

    // ── E-Way Pagination & Selection Commands ─────────────────────────
    [RelayCommand]
    private async Task EwayPrevPageAsync()
    {
        if (!HasEwayPrev) return;
        EwayPage--;
        await LoadEwayDataAsync();
    }

    [RelayCommand]
    private async Task EwayNextPageAsync()
    {
        if (!HasEwayNext) return;
        EwayPage++;
        await LoadEwayDataAsync();
    }

    [RelayCommand]
    private void ToggleSelectAllEway()
    {
        IsAllEwaySelected = !IsAllEwaySelected;
        foreach (var c in EwayCandidates) c.IsSelected = IsAllEwaySelected;
    }

    // ── Warnings Commands ─────────────────────────────────────────────
    [RelayCommand]
    private void ToggleWarningsDrawer() => IsWarningsDrawerOpen = !IsWarningsDrawerOpen;

    [RelayCommand]
    private async Task OpenWarningDocAsync(GstWarning? warning)
    {
        if (warning == null || string.IsNullOrWhiteSpace(warning.DocId)) return;
        SetBusy(true, "Opening document…");
        try
        {
            var docType = warning.DocType?.ToLowerInvariant();
            if ((docType == "sale" || docType == "franchise_sale") && Permissions.HasModule(AppModules.Sales))
            {
                var detail = await _salesService.GetDetailAsync(warning.DocId);
                if (detail != null) new SaleViewWindow(detail) { Owner = Application.Current.MainWindow }.ShowDialog();
            }
            else if (docType == "purchase" && Permissions.HasModule(AppModules.Purchases))
            {
                var inv = await _purchaseService.GetByIdAsync(warning.DocId);
                if (inv != null) new PurchaseViewWindow(inv) { Owner = Application.Current.MainWindow }.ShowDialog();
            }
            else if (docType == "sale_return" && Permissions.HasModule(AppModules.Returns))
            {
                var ret = await _salesService.GetSaleReturnByIdAsync(warning.DocId);
                if (ret != null) new SaleReturnViewWindow(ret) { Owner = Application.Current.MainWindow }.ShowDialog();
            }
        }
        catch (Exception ex)
        {
            SetError($"Could not open document: {ex.Message}");
        }
        finally
        {
            SetBusy(false, string.Empty);
        }
    }

    // ── Download GSTR-1 JSON ──────────────────────────────────────────
    [RelayCommand]
    private async Task DownloadGstr1JsonAsync()
    {
        if (!IsFilingScope)
        {
            SetError("GSTR-1 JSON can only be downloaded for a filing scope (business GSTIN or franchise store with GSTIN).");
            return;
        }

        var force = false;
        if (HasErrors)
        {
            if (!IsSuperAdmin)
            {
                SetError($"Please resolve the {WarningCounts.Error} validation error(s) before downloading the GSTR-1 filing JSON.");
                return;
            }
            if (!DialogService.Confirm(
                $"There are {WarningCounts.Error} validation error(s). Super admins may force download for testing, but the GST portal will reject the file.\n\nForce download anyway?",
                "Validation Errors"))
            {
                return;
            }
            force = true;
        }

        var query = BuildGstQuery();
        var defaultName = $"GSTR1_{Meta?.Gstin}_{Meta?.Fp}.json";
        var sfd = new SaveFileDialog
        {
            Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
            FileName = defaultName,
            Title = "Save GSTR-1 JSON for Portal Upload",
        };
        if (sfd.ShowDialog() != true) return;

        SetBusy(true, "Downloading GSTR-1 JSON…");
        try
        {
            var res = await _gstService.DownloadGstr1JsonAsync(query, force);
            if (!res.Success || string.IsNullOrEmpty(res.Content))
            {
                SetError(res.Message);
                return;
            }

            await File.WriteAllTextAsync(sfd.FileName, res.Content);
            SetBusy(false, "GSTR-1 JSON saved successfully.");
            PromptOpenFile(sfd.FileName);
        }
        catch (Exception ex)
        {
            SetError($"Failed to save JSON: {ex.Message}");
        }
        finally
        {
            SetBusy(false, StatusMessage);
        }
    }

    // ── Download E-Way JSON ───────────────────────────────────────────
    [RelayCommand]
    private async Task DownloadEwayJsonAsync()
    {
        var selected = EwayCandidates.Where(c => c.IsSelected).ToList();
        if (selected.Count == 0)
        {
            SetError("Select at least one invoice candidate to generate an E-Way bill JSON.");
            return;
        }

        var sfd = new SaveFileDialog
        {
            Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
            FileName = $"EWB_{Meta?.Gstin}_{DateTime.Now:yyyyMMdd-HHmm}.json",
            Title = "Save NIC E-Way Bill Bulk Upload JSON",
        };
        if (sfd.ShowDialog() != true) return;

        SetBusy(true, "Generating E-Way bill JSON…");
        try
        {
            var defaults = new EwayTransportDefaults
            {
                TransporterId = string.IsNullOrWhiteSpace(TransporterId) ? null : TransporterId.Trim(),
                TransporterName = string.IsNullOrWhiteSpace(TransporterName) ? null : TransporterName.Trim(),
                TransMode = TransMode,
                TransDistance = TransDistance > 0 ? TransDistance : null,
                VehicleNo = string.IsNullOrWhiteSpace(VehicleNo) ? null : VehicleNo.Trim().ToUpperInvariant(),
                VehicleType = VehicleType,
            };

            var query = BuildGstQuery();
            var ids = selected.Select(s => s.InvoiceId).ToList();
            var res = await _gstService.DownloadEwayJsonAsync(query, ids, defaults);
            if (!res.Success || string.IsNullOrEmpty(res.Content))
            {
                SetError(res.Message);
                return;
            }

            await File.WriteAllTextAsync(sfd.FileName, res.Content);
            SetBusy(false, "E-Way bill JSON saved successfully.");
            PromptOpenFile(sfd.FileName);
        }
        catch (Exception ex)
        {
            SetError($"Failed to save E-Way JSON: {ex.Message}");
        }
        finally
        {
            SetBusy(false, StatusMessage);
        }
    }

    // ── Export Offline CSV ────────────────────────────────────────────
    [RelayCommand]
    private async Task ExportOfflineCsvAsync()
    {
        var tableKey = SelectedTableOption?.Key ?? "b2b";
        var sfd = new SaveFileDialog
        {
            Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
            FileName = $"GSTR1_{tableKey.ToUpperInvariant()}_{Meta?.Fp}.csv",
            Title = $"Save {tableKey.ToUpperInvariant()} CSV for Offline Tool",
        };
        if (sfd.ShowDialog() != true) return;

        SetBusy(true, "Exporting CSV…");
        try
        {
            byte[] bytes;
            switch (tableKey)
            {
                case "b2b":
                    var b2bHeaders = new[] { "GSTIN/UIN of Recipient", "Receiver Name", "Invoice Number", "Invoice date", "Invoice Value", "Place Of Supply", "Reverse Charge", "Applicable % of Tax Rate", "Invoice Type", "E-Commerce GSTIN", "Rate", "Taxable Value", "Cess Amount" };
                    bytes = CsvWriter.Write(b2bHeaders, B2bRows, r => new[] { r.Ctin, r.ReceiverName, r.InvoiceNo, r.InvoiceDate, r.InvoiceValue.ToString("F2"), r.Pos, r.ReverseCharge, "", r.InvoiceType, "", r.Rate.ToString("F2"), r.TaxableValue.ToString("F2"), r.Cess.ToString("F2") });
                    break;
                case "b2cl":
                    var b2clHeaders = new[] { "Invoice Number", "Invoice date", "Invoice Value", "Place Of Supply", "Applicable % of Tax Rate", "Rate", "Taxable Value", "Cess Amount", "E-Commerce GSTIN" };
                    bytes = CsvWriter.Write(b2clHeaders, B2clRows, r => new[] { r.InvoiceNo, r.InvoiceDate, r.InvoiceValue.ToString("F2"), r.Pos, "", r.Rate.ToString("F2"), r.TaxableValue.ToString("F2"), r.Cess.ToString("F2"), "" });
                    break;
                case "b2cs":
                    var b2csHeaders = new[] { "Type", "Place Of Supply", "Applicable % of Tax Rate", "Rate", "Taxable Value", "Cess Amount", "E-Commerce GSTIN" };
                    bytes = CsvWriter.Write(b2csHeaders, B2csRows, r => new[] { r.Type, r.Pos, "", r.Rate.ToString("F2"), r.TaxableValue.ToString("F2"), r.Cess.ToString("F2"), "" });
                    break;
                case "cdnr":
                    var cdnrHeaders = new[] { "GSTIN/UIN of Recipient", "Receiver Name", "Note Number", "Note Date", "Note Type", "Place Of Supply", "Reverse Charge", "Note Supply Type", "Note Value", "Applicable % of Tax Rate", "Rate", "Taxable Value", "Cess Amount" };
                    bytes = CsvWriter.Write(cdnrHeaders, CdnrRows, r => new[] { r.Ctin, r.ReceiverName, r.NoteNo, r.NoteDate, r.NoteType, r.Pos, r.ReverseCharge, r.NoteSupplyType, r.NoteValue.ToString("F2"), "", r.Rate.ToString("F2"), r.TaxableValue.ToString("F2"), r.Cess.ToString("F2") });
                    break;
                case "cdnur":
                    var cdnurHeaders = new[] { "UR Type", "Note Number", "Note Date", "Note Type", "Place Of Supply", "Note Value", "Applicable % of Tax Rate", "Rate", "Taxable Value", "Cess Amount" };
                    bytes = CsvWriter.Write(cdnurHeaders, CdnurRows, r => new[] { r.UrType, r.NoteNo, r.NoteDate, r.NoteType, r.Pos, r.NoteValue.ToString("F2"), "", r.Rate.ToString("F2"), r.TaxableValue.ToString("F2"), r.Cess.ToString("F2") });
                    break;
                case "exemp":
                    var nilHeaders = new[] { "Description", "Nil Rated Supplies", "Exempted Supplies", "Non-GST Supplies" };
                    bytes = CsvWriter.Write(nilHeaders, NilRows, r => new[] { r.Description, r.NilAmount.ToString("F2"), r.ExemptAmount.ToString("F2"), r.NonGstAmount.ToString("F2") });
                    break;
                case "docs":
                    var docsHeaders = new[] { "Nature of Document", "Sr. No. From", "Sr. No. To", "Total Number", "Cancelled", "Net Issued" };
                    bytes = CsvWriter.Write(docsHeaders, DocsRows, r => new[] { r.Nature, r.From, r.To, r.Totnum.ToString(), r.Cancel.ToString(), r.NetIssue.ToString() });
                    break;
                default:
                    bytes = Array.Empty<byte>();
                    break;
            }

            await File.WriteAllBytesAsync(sfd.FileName, bytes);
            SetBusy(false, "CSV exported successfully.");
            PromptOpenFile(sfd.FileName);
        }
        catch (Exception ex)
        {
            SetError($"Failed to export CSV: {ex.Message}");
        }
        finally
        {
            SetBusy(false, StatusMessage);
        }
    }

    // ── Export Full Multi-sheet Workbook ─────────────────────────────
    [RelayCommand]
    private void ExportFullWorkbook()
    {
        var sfd = new SaveFileDialog
        {
            Filter = "Excel Workbook (*.xlsx)|*.xlsx",
            FileName = $"GST_Returns_{Meta?.Gstin}_{Meta?.Fp}.xlsx",
            Title = "Export GST Return Summary Workbook",
        };
        if (sfd.ShowDialog() != true) return;

        SetBusy(true, "Building Excel workbook…");
        try
        {
            using var wb = new XLWorkbook();

            // Sheet 1: GSTR-1 Summary
            var wsSummary = wb.Worksheets.Add("GSTR-1 Summary");
            wsSummary.Cell(1, 1).Value = "Business Name:"; wsSummary.Cell(1, 2).Value = Meta?.LegalName ?? string.Empty;
            wsSummary.Cell(2, 1).Value = "GSTIN:"; wsSummary.Cell(2, 2).Value = Meta?.Gstin ?? string.Empty;
            wsSummary.Cell(3, 1).Value = "Period:"; wsSummary.Cell(3, 2).Value = $"{SelectedPeriod?.Label} ({Meta?.From} to {Meta?.To})";
            wsSummary.Cell(4, 1).Value = "Filing Scope:"; wsSummary.Cell(4, 2).Value = FilingBadgeText;

            wsSummary.Cell(6, 1).Value = "Table";
            wsSummary.Cell(6, 2).Value = "Description";
            wsSummary.Cell(6, 3).Value = "Count";
            wsSummary.Cell(6, 4).Value = "Taxable Value (₹)";
            wsSummary.Cell(6, 5).Value = "IGST (₹)";
            wsSummary.Cell(6, 6).Value = "CGST (₹)";
            wsSummary.Cell(6, 7).Value = "SGST (₹)";
            wsSummary.Cell(6, 8).Value = "Cess (₹)";
            wsSummary.Cell(6, 9).Value = "Total Tax (₹)";
            wsSummary.Range(6, 1, 6, 9).Style.Font.Bold = true;
            wsSummary.Range(6, 1, 6, 9).Style.Fill.BackgroundColor = XLColor.FromHtml("#E8ECF1");

            var summaryRows = new (string Table, string Desc, GstTableTotals Totals)[]
            {
                ("4A", "B2B Invoices", TableTotals.B2b),
                ("5A", "B2CL (Large) Invoices", TableTotals.B2cl),
                ("7", "B2CS (Small) Supplies", TableTotals.B2cs),
                ("9B", "Credit / Debit Notes (Registered)", TableTotals.Cdnr),
                ("9B", "Credit / Debit Notes (Unregistered)", TableTotals.Cdnur),
                ("8", "Nil / Exempt Supplies", TableTotals.Exemp),
                ("12", "HSN Summary", TableTotals.Hsn),
                ("13", "Documents Issued", TableTotals.Docs),
            };

            var r = 7;
            foreach (var item in summaryRows)
            {
                wsSummary.Cell(r, 1).Value = item.Table;
                wsSummary.Cell(r, 2).Value = item.Desc;
                wsSummary.Cell(r, 3).Value = item.Totals.Count;
                wsSummary.Cell(r, 4).Value = (double)item.Totals.Txval;
                wsSummary.Cell(r, 5).Value = (double)item.Totals.Iamt;
                wsSummary.Cell(r, 6).Value = (double)item.Totals.Camt;
                wsSummary.Cell(r, 7).Value = (double)item.Totals.Samt;
                wsSummary.Cell(r, 8).Value = (double)item.Totals.Csamt;
                wsSummary.Cell(r, 9).Value = (double)item.Totals.TotalTax;
                r++;
            }
            wsSummary.Columns().AdjustToContents();

            // Sheet 2: GSTR-3B
            if (Gstr3b != null)
            {
                var ws3b = wb.Worksheets.Add("GSTR-3B");
                ws3b.Cell(1, 1).Value = "3.1 Outward & Inward Reverse Charge Supplies";
                ws3b.Cell(1, 1).Style.Font.Bold = true;
                ws3b.Cell(2, 1).Value = "Nature of Supply";
                ws3b.Cell(2, 2).Value = "Taxable Value (₹)";
                ws3b.Cell(2, 3).Value = "IGST (₹)";
                ws3b.Cell(2, 4).Value = "CGST (₹)";
                ws3b.Cell(2, 5).Value = "SGST (₹)";
                ws3b.Cell(2, 6).Value = "Cess (₹)";
                ws3b.Range(2, 1, 2, 6).Style.Font.Bold = true;

                var s31 = Gstr3b.Sections.Section31;
                void Write31Row(int rowIdx, string label, GstAmounts amt)
                {
                    ws3b.Cell(rowIdx, 1).Value = label;
                    ws3b.Cell(rowIdx, 2).Value = (double)amt.Txval;
                    ws3b.Cell(rowIdx, 3).Value = (double)amt.Iamt;
                    ws3b.Cell(rowIdx, 4).Value = (double)amt.Camt;
                    ws3b.Cell(rowIdx, 5).Value = (double)amt.Samt;
                    ws3b.Cell(rowIdx, 6).Value = (double)amt.Csamt;
                }
                Write31Row(3, "(a) Outward Taxable Supplies (other than zero, nil, exempt)", s31.A);
                Write31Row(4, "(b) Outward Taxable Supplies (Zero Rated)", s31.B);
                Write31Row(5, "(c) Other Outward Supplies (Nil Rated, Exempted)", s31.C);
                Write31Row(6, "(d) Inward Supplies (Liable to Reverse Charge)", s31.D);
                Write31Row(7, "(e) Non-GST Outward Supplies", s31.E);

                ws3b.Cell(9, 1).Value = "4. Eligible ITC";
                ws3b.Cell(9, 1).Style.Font.Bold = true;
                ws3b.Range(10, 1, 10, 6).Style.Font.Bold = true;
                var s4 = Gstr3b.Sections.Section4;
                Write31Row(11, "(A)(3) Inward Supplies liable to Reverse Charge", s4.A3);
                Write31Row(12, "(A)(5) All Other ITC (Purchases)", s4.A5);
                Write31Row(13, "(B)(2) Others (Reversals)", s4.B2);
                Write31Row(14, "(C) Net ITC Available", s4.Net);
                Write31Row(15, "(D) Ineligible ITC", s4.D);

                ws3b.Cell(17, 1).Value = "6.1 Payment of Tax (Set-Off)";
                ws3b.Cell(17, 1).Style.Font.Bold = true;
                var s61 = Gstr3b.Sections.Section61;
                ws3b.Cell(18, 1).Value = "Head"; ws3b.Cell(18, 2).Value = "Total Tax Payable"; ws3b.Cell(18, 3).Value = "Paid via ITC"; ws3b.Cell(18, 4).Value = "Paid in Cash";
                ws3b.Range(18, 1, 18, 4).Style.Font.Bold = true;
                ws3b.Cell(19, 1).Value = "Integrated Tax"; ws3b.Cell(19, 2).Value = (double)s61.TotalLiability.Iamt; ws3b.Cell(19, 3).Value = (double)s61.ItcUsed.Iamt; ws3b.Cell(19, 4).Value = (double)s61.CashPayable.Iamt;
                ws3b.Cell(20, 1).Value = "Central Tax"; ws3b.Cell(20, 2).Value = (double)s61.TotalLiability.Camt; ws3b.Cell(20, 3).Value = (double)s61.ItcUsed.Camt; ws3b.Cell(20, 4).Value = (double)s61.CashPayable.Camt;
                ws3b.Cell(21, 1).Value = "State/UT Tax"; ws3b.Cell(21, 2).Value = (double)s61.TotalLiability.Samt; ws3b.Cell(21, 3).Value = (double)s61.ItcUsed.Samt; ws3b.Cell(21, 4).Value = (double)s61.CashPayable.Samt;
                ws3b.Cell(22, 1).Value = "Cess"; ws3b.Cell(22, 2).Value = (double)s61.TotalLiability.Csamt; ws3b.Cell(22, 3).Value = (double)s61.ItcUsed.Csamt; ws3b.Cell(22, 4).Value = (double)s61.CashPayable.Csamt;

                ws3b.Columns().AdjustToContents();
            }

            // Sheet 3: Warnings
            if (Warnings.Count > 0)
            {
                var wsWarn = wb.Worksheets.Add("Warnings");
                wsWarn.Cell(1, 1).Value = "Severity";
                wsWarn.Cell(1, 2).Value = "Code";
                wsWarn.Cell(1, 3).Value = "Doc Type";
                wsWarn.Cell(1, 4).Value = "Doc No";
                wsWarn.Cell(1, 5).Value = "Field";
                wsWarn.Cell(1, 6).Value = "Message";
                wsWarn.Range(1, 1, 1, 6).Style.Font.Bold = true;
                wsWarn.Range(1, 1, 1, 6).Style.Fill.BackgroundColor = XLColor.FromHtml("#FEE2E2");

                var wRow = 2;
                foreach (var w in Warnings)
                {
                    wsWarn.Cell(wRow, 1).Value = w.Severity;
                    wsWarn.Cell(wRow, 2).Value = w.Code;
                    wsWarn.Cell(wRow, 3).Value = w.DocType;
                    wsWarn.Cell(wRow, 4).Value = w.DocNo;
                    wsWarn.Cell(wRow, 5).Value = w.Field;
                    wsWarn.Cell(wRow, 6).Value = w.Message;
                    wRow++;
                }
                wsWarn.Columns().AdjustToContents();
            }

            wb.SaveAs(sfd.FileName);
            SetBusy(false, "Workbook exported successfully.");
            PromptOpenFile(sfd.FileName);
        }
        catch (Exception ex)
        {
            SetError($"Failed to export Excel: {ex.Message}");
        }
        finally
        {
            SetBusy(false, StatusMessage);
        }
    }

    private static void PromptOpenFile(string path)
    {
        if (DialogService.Confirm($"Export saved to:\n{path}\n\nDo you want to open the file now?", "Export Saved"))
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch { /* system association error */ }
        }
    }

    // ── Base ReportListViewModel ExportableList Support ───────────────
    public override IReadOnlyList<ExportColumn> ExportColumns =>
        new ExportColumnBuilder<GstB2bRow>()
            .Text("GSTIN", r => r.Ctin)
            .Text("Receiver Name", r => r.ReceiverName)
            .Text("Invoice No", r => r.InvoiceNo)
            .Text("Date", r => r.InvoiceDate)
            .Currency("Value", r => r.InvoiceValue, ExportTotal.Sum)
            .Text("POS", r => $"{r.Pos} - {r.PosName}")
            .Percent("Rate", r => r.Rate)
            .Currency("Taxable Value", r => r.TaxableValue, ExportTotal.Sum)
            .Currency("IGST", r => r.Iamt, ExportTotal.Sum)
            .Currency("CGST", r => r.Camt, ExportTotal.Sum)
            .Currency("SGST", r => r.Samt, ExportTotal.Sum)
            .Currency("Cess", r => r.Cess, ExportTotal.Sum)
            .Build();

    protected override async Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct)
    {
        var gstQ = BuildGstQuery();
        var res = await _gstService.GetTableAsync<GstB2bRow>("b2b", gstQ, query.Page, query.PageSize);
        return new ExportPage(res?.Data.Cast<object>().ToList() ?? new List<object>(), res?.Pagination.Total ?? 0);
    }
}
