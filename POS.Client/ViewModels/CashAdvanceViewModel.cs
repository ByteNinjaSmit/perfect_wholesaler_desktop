using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;

namespace POS.Client.ViewModels;

/// <summary>
/// Party Advances: money lent to suppliers / customers. Staff advances are given and received back on the
/// Staff screen. Party data is head office only.
/// </summary>
public partial class CashAdvanceViewModel : BaseViewModel, IExportableList
{
    private readonly ICashAdvanceService _advanceService;
    private readonly IPartyService _partyService;
    private readonly IPermissionService _permissions;
    private readonly ITabularExportService _exporter;
    private readonly ICashBankService _cashBank;
    private List<Account> _allAccounts = new();

    private const int PageSize = 30;
    private const int PartyPickerSize = 200;
    private const string CancelledStatus = "cancelled";

    /// <summary>Party pick-list item.</summary>
    public sealed class Counterparty
    {
        public string Id { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public override string ToString() => Name;
    }

    // ── Create form ─────────────────────────────────────────────────
    [ObservableProperty] private Counterparty? _selectedCounterparty;
    [ObservableProperty] private decimal _amount;
    [ObservableProperty] private Account? _selectedPayAccount;
    [ObservableProperty] private DateTime _issueDate = IstDateTime.Today;
    [ObservableProperty] private DateTime? _dueDate;
    [ObservableProperty] private string _reason = string.Empty;
    [ObservableProperty] private string _notes = string.Empty;

    // ── Repay panel (selected row) ──────────────────────────────────
    [ObservableProperty] private CashAdvance? _selectedAdvance;
    [ObservableProperty] private decimal _repayAmount;
    [ObservableProperty] private Account? _selectedRepayAccount;
    [ObservableProperty] private string _repayNote = string.Empty;

    // ── Stats ───────────────────────────────────────────────────────
    [ObservableProperty] private decimal _totalGiven;
    [ObservableProperty] private decimal _totalReturned;
    [ObservableProperty] private decimal _totalPending;
    [ObservableProperty] private int _openCount;

    // ── List / filter / pagination ──────────────────────────────────
    [ObservableProperty] private StaffEnums.Option? _filterStatus;
    [ObservableProperty] private int _currentPage = 1;
    [ObservableProperty] private int _totalPages = 1;
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private bool _hasNextPage;
    [ObservableProperty] private bool _hasPrevPage;

    public ObservableCollection<CashAdvance> Advances { get; } = new();
    public ObservableCollection<Counterparty> Counterparties { get; } = new();
    /// <summary>Cash &amp; Bank accounts an advance may be paid from.</summary>
    public ObservableCollection<Account> PayAccounts { get; } = new();
    public ObservableCollection<Account> RepayAccounts { get; } = new();
    public ObservableCollection<StaffEnums.Option> StatusFilters { get; } = new();

    public bool CanCreate => _permissions.CanSeeSuppliers && _permissions.CanCreate(AppModules.CashAdvances);
    public bool CanUpdate => _permissions.CanSeeSuppliers && _permissions.CanUpdate(AppModules.CashAdvances);
    public bool HasSelection => SelectedAdvance != null;

    public CashAdvanceViewModel(ICashAdvanceService advanceService, IPartyService partyService,
        IPermissionService permissions, ITabularExportService exporter, ICashBankService cashBank)
    {
        _cashBank = cashBank;
        _advanceService = advanceService;
        _partyService = partyService;
        _permissions = permissions;
        _exporter = exporter;

        StatusFilters.Add(new StaffEnums.Option { Value = string.Empty, Label = "All Status" });
        foreach (var s in StaffEnums.AdvanceStatusOptions) StatusFilters.Add(s);
        _filterStatus = StatusFilters.FirstOrDefault();
    }

    partial void OnSelectedAdvanceChanged(CashAdvance? value)
    {
        OnPropertyChanged(nameof(HasSelection));
        RefreshRepayAccounts();
        if (value != null)
        {
            RepayAmount = value.AmountPending;
            RepayNote = string.Empty;
        }
    }

    private static void Fill(ObservableCollection<Account> target, IEnumerable<Account> source)
    {
        target.Clear();
        foreach (var a in source) target.Add(a);
    }

    private void RefreshPayAccounts()
    {
        Fill(PayAccounts, AdvanceRules.PayAccounts(_allAccounts, borrowerStoreId: null));
        SelectedPayAccount = PayAccounts.FirstOrDefault();
    }

    private void RefreshRepayAccounts()
    {
        Fill(RepayAccounts, _allAccounts.Where(AdvanceRules.IsCashOrBank));
        SelectedRepayAccount = RepayAccounts.FirstOrDefault();
    }

    [RelayCommand]
    public async Task InitAsync()
    {
        // The list of a store user would be staff advances, which live on the Staff screen.
        if (!_permissions.CanSeeSuppliers) return;
        try { _allAccounts = await _cashBank.GetAccountsAsync(); }
        catch { _allAccounts = new List<Account>(); }
        RefreshPayAccounts();
        RefreshRepayAccounts();
        await LoadPartiesAsync();
        await LoadStatsAsync();
        await LoadAdvancesAsync();
    }

    private async Task LoadPartiesAsync()
    {
        Counterparties.Clear();
        SelectedCounterparty = null;
        try
        {
            var paged = await _partyService.GetAllAsync(1, PartyPickerSize);
            foreach (var p in paged.Items)
                Counterparties.Add(new Counterparty { Id = p.Id, Name = string.IsNullOrEmpty(p.Mobile) ? p.Name : $"{p.Name} ({p.Mobile})" });
        }
        catch (Exception ex) { SetError(ex.Message); }
    }

    // The server's totals mix staff advances in, so the party ones are added up here.
    private async Task LoadStatsAsync()
    {
        try
        {
            var all = await ExportPageLoop.LoadAllAsync(
                async (page, _) => ToExportPage(await FetchAsync(page, ExportLimits.FetchPageSize, status: null)),
                ExportLimits.MaxRowsExcel);
            var live = all.Rows.Cast<CashAdvance>().Where(a => a.Status != CancelledStatus).ToList();
            TotalGiven = live.Sum(a => a.Amount);
            TotalReturned = live.Sum(a => a.AmountReturned);
            TotalPending = live.Sum(a => a.AmountPending);
            OpenCount = live.Count(a => a.CanRepay);
        }
        catch { /* stats optional */ }
    }

    [RelayCommand]
    public async Task CreateAsync()
    {
        if (!CanCreate) { SetError("You don't have permission to issue advances."); return; }
        if (SelectedCounterparty == null || string.IsNullOrEmpty(SelectedCounterparty.Id))
        {
            SetError("Please select a party.");
            return;
        }
        if (AdvanceRules.Problem(SelectedPayAccount, Amount) is { } problem) { SetError(problem); return; }

        var request = AdvanceRules.Request(AdvanceRules.PartyBorrower, SelectedCounterparty.Id,
            SelectedCounterparty.Name, borrowerStoreId: null, SelectedPayAccount!, Amount, IssueDate, DueDate,
            Reason, Notes, _permissions.IsCentralUser);

        SetBusy(true, "Issuing advance…");
        try
        {
            var result = await _advanceService.CreateAsync(request);
            if (result.Success)
            {
                SetBusy(false, "Advance issued.");
                ClearForm();
                await LoadStatsAsync();
                await LoadAdvancesAsync();
            }
            else SetError(result.Message.Length > 0 ? result.Message : "Failed to issue advance.");
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, StatusMessage); }
    }

    [RelayCommand]
    public async Task RepayAsync()
    {
        if (SelectedAdvance == null) { SetError("Select an advance to record repayment."); return; }
        if (!CanUpdate) { SetError("You don't have permission to record repayments."); return; }
        if (!SelectedAdvance.CanRepay) { SetError("This advance is already settled or cancelled."); return; }
        if (RepayAmount <= 0 || RepayAmount > SelectedAdvance.AmountPending + 0.01m)
        {
            SetError($"Repayment must be between 0 and the pending amount (₹{SelectedAdvance.AmountPending:N2}).");
            return;
        }

        var request = new RepayAdvanceRequest
        {
            Amount = RepayAmount,
            PaymentMode = AdvanceRules.ModeOf(SelectedRepayAccount),
            AccountId = SelectedRepayAccount?.Id,
            Note = string.IsNullOrWhiteSpace(RepayNote) ? null : RepayNote.Trim(),
        };

        SetBusy(true, "Recording repayment…");
        try
        {
            var result = await _advanceService.RepayAsync(SelectedAdvance.Id, request);
            if (result.Success)
            {
                SetBusy(false, "Repayment recorded.");
                SelectedAdvance = null;
                await LoadStatsAsync();
                await LoadAdvancesAsync();
            }
            else SetError(result.Message.Length > 0 ? result.Message : "Repayment failed.");
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, StatusMessage); }
    }

    [RelayCommand]
    public void ClearForm()
    {
        Amount = 0;
        IssueDate = IstDateTime.Today;
        DueDate = null;
        Reason = string.Empty;
        Notes = string.Empty;
        SelectedCounterparty = null;
        ClearError();
    }

    [RelayCommand] public async Task SearchAsync() { CurrentPage = 1; await LoadAdvancesAsync(); }

    [RelayCommand]
    public async Task NextPageAsync()
    {
        if (!HasNextPage) return;
        CurrentPage++;
        await LoadAdvancesAsync();
    }

    [RelayCommand]
    public async Task PrevPageAsync()
    {
        if (!HasPrevPage) return;
        CurrentPage--;
        await LoadAdvancesAsync();
    }

    private Task<PagedResponse<CashAdvance>> FetchAsync(int page, int pageSize, string? status) =>
        _advanceService.GetPagedAsync(page, pageSize, status, AdvanceRules.PartyBorrower);

    private string? StatusFilterValue => string.IsNullOrEmpty(FilterStatus?.Value) ? null : FilterStatus!.Value;

    private static ExportPage ToExportPage(PagedResponse<CashAdvance> paged) =>
        new(paged.Items.Cast<object>().ToList(), paged.TotalCount);

    private async Task LoadAdvancesAsync()
    {
        SetBusy(true, "Loading advances…");
        try
        {
            var paged = await FetchAsync(CurrentPage, PageSize, StatusFilterValue);
            Advances.Clear();
            foreach (var a in paged.Items) Advances.Add(a);
            TotalCount = paged.TotalCount;
            TotalPages = Math.Max(1, paged.TotalPages);
            HasNextPage = CurrentPage < TotalPages;
            HasPrevPage = CurrentPage > 1;
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    // ── Export (Excel / PDF) ───────────────────────────────────────────
    public bool CanExport => _permissions.CanSeeSuppliers && _permissions.CanExport(AppModules.CashAdvances);

    public string ExportTitle => "Party Advances";

    public IReadOnlyList<ExportColumn> ExportColumns { get; } = ExportColumnBuilder.For<CashAdvance>()
        .Text("Party", a => a.CounterpartyName)
        .Currency("Amount", a => a.Amount, ExportTotal.Sum)
        .Currency("Returned", a => a.AmountReturned, ExportTotal.Sum)
        .Currency("Pending", a => a.AmountPending, ExportTotal.Sum)
        .Text("Mode", a => a.PaymentMode)
        .Text("Issue Date", a => a.IssueDateLabel)
        .Text("Status", a => a.StatusLabel)
        .Text("Reason", a => a.Reason)
        .Build();

    public IReadOnlyList<(string, string)> ExportFilterSummary() =>
        StatusFilterValue == null ? new List<(string, string)>() : new List<(string, string)> { ("Status", FilterStatus!.Label) };

    public async Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct) =>
        ToExportPage(await FetchAsync(page, pageSize, StatusFilterValue));

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
