using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;

namespace POS.Client.ViewModels;

public partial class CashAdvanceViewModel : BaseViewModel, IExportableList
{
    private readonly ICashAdvanceService _advanceService;
    private readonly IStaffService _staffService;
    private readonly IPartyService _partyService;
    private readonly IPermissionService _permissions;
    private readonly ITabularExportService _exporter;
    private readonly ICashBankService _cashBank;
    private List<Account> _allAccounts = new();

    private const int PageSize = 30;

    /// <summary>Counterparty pick-list item (staff or party).</summary>
    public sealed class Counterparty
    {
        public string Id { get; init; } = string.Empty;
        public string? StoreId { get; init; }
        public string Name { get; init; } = string.Empty;
        public override string ToString() => Name;
    }

    // ── Create form ─────────────────────────────────────────────────
    [ObservableProperty] private StaffEnums.Option? _counterpartyType;
    [ObservableProperty] private Counterparty? _selectedCounterparty;
    [ObservableProperty] private decimal _amount;
    [ObservableProperty] private StaffEnums.Option? _paymentMode;
    [ObservableProperty] private Account? _selectedPayAccount;
    [ObservableProperty] private DateTime _issueDate = DateTime.Today;
    [ObservableProperty] private DateTime? _dueDate;
    [ObservableProperty] private string _reason = string.Empty;
    [ObservableProperty] private string _notes = string.Empty;

    // ── Repay panel (selected row) ──────────────────────────────────
    [ObservableProperty] private CashAdvance? _selectedAdvance;
    [ObservableProperty] private decimal _repayAmount;
    [ObservableProperty] private StaffEnums.Option? _repayMode;
    [ObservableProperty] private Account? _selectedRepayAccount;
    [ObservableProperty] private string _repayNote = string.Empty;

    // ── Stats ───────────────────────────────────────────────────────
    [ObservableProperty] private decimal _totalGiven;
    [ObservableProperty] private decimal _totalReturned;
    [ObservableProperty] private decimal _totalPending;
    [ObservableProperty] private int _openCount;

    // ── List / filter / pagination ──────────────────────────────────
    [ObservableProperty] private StaffEnums.Option? _filterStatus;
    [ObservableProperty] private StaffEnums.Option? _filterType;
    [ObservableProperty] private int _currentPage = 1;
    [ObservableProperty] private int _totalPages = 1;
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private bool _hasNextPage;
    [ObservableProperty] private bool _hasPrevPage;

    public ObservableCollection<CashAdvance> Advances { get; } = new();
    public ObservableCollection<Counterparty> Counterparties { get; } = new();
    /// <summary>Cash &amp; Bank accounts matching the chosen payment mode (and the staff's store).</summary>
    public ObservableCollection<Account> PayAccounts { get; } = new();
    public ObservableCollection<Account> RepayAccounts { get; } = new();
    public IReadOnlyList<StaffEnums.Option> CounterpartyTypeOptions => StaffEnums.CounterpartyTypeOptions;
    public IReadOnlyList<StaffEnums.Option> PayModeOptions => StaffEnums.PayModeOptions;
    public ObservableCollection<StaffEnums.Option> StatusFilters { get; } = new();
    public ObservableCollection<StaffEnums.Option> TypeFilters { get; } = new();

    public bool CanCreate => _permissions.CanCreate(AppModules.CashAdvances);
    public bool CanUpdate => _permissions.CanUpdate(AppModules.CashAdvances);
    public bool HasSelection => SelectedAdvance != null;

    public CashAdvanceViewModel(ICashAdvanceService advanceService, IStaffService staffService,
        IPartyService partyService, IPermissionService permissions, ITabularExportService exporter,
        ICashBankService cashBank)
    {
        _cashBank = cashBank;
        _advanceService = advanceService;
        _staffService = staffService;
        _partyService = partyService;
        _permissions = permissions;
        _exporter = exporter;

        _counterpartyType = StaffEnums.CounterpartyTypeOptions.FirstOrDefault();
        _paymentMode = StaffEnums.PayModeOptions.FirstOrDefault();
        _repayMode = StaffEnums.PayModeOptions.FirstOrDefault();

        StatusFilters.Add(new StaffEnums.Option { Value = string.Empty, Label = "All Status" });
        foreach (var s in StaffEnums.AdvanceStatusOptions) StatusFilters.Add(s);
        _filterStatus = StatusFilters.FirstOrDefault();

        TypeFilters.Add(new StaffEnums.Option { Value = string.Empty, Label = "All Types" });
        foreach (var t in StaffEnums.CounterpartyTypeOptions) TypeFilters.Add(t);
        _filterType = TypeFilters.FirstOrDefault();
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

    partial void OnCounterpartyTypeChanged(StaffEnums.Option? value) => _ = LoadCounterpartiesAsync();

    partial void OnPaymentModeChanged(StaffEnums.Option? value) => RefreshPayAccounts();
    partial void OnSelectedCounterpartyChanged(Counterparty? value) => RefreshPayAccounts();
    partial void OnRepayModeChanged(StaffEnums.Option? value) => RefreshRepayAccounts();

    // cash → cash drawer, upi → UPI, every other mode settles through a bank account.
    private static string AccountTypeFor(string? mode) => mode switch
    {
        "cash" => CashEnums.AccountCash,
        "upi" => CashEnums.AccountUpi,
        _ => CashEnums.AccountBank,
    };

    private static void Fill(ObservableCollection<Account> target, IEnumerable<Account> source)
    {
        target.Clear();
        foreach (var a in source) target.Add(a);
    }

    // The staff member's store drawer plus business-level accounts; a party has no store.
    private void RefreshPayAccounts()
    {
        var type = AccountTypeFor(PaymentMode?.Value);
        var store = SelectedCounterparty?.StoreId;
        Fill(PayAccounts, _allAccounts.Where(a => a.Type == type
            && (string.IsNullOrEmpty(store) || a.Store == null || a.Store.Id == store)));
        SelectedPayAccount = PayAccounts.FirstOrDefault();
    }

    private void RefreshRepayAccounts()
    {
        var type = AccountTypeFor(RepayMode?.Value);
        Fill(RepayAccounts, _allAccounts.Where(a => a.Type == type));
        SelectedRepayAccount = RepayAccounts.FirstOrDefault();
    }

    [RelayCommand]
    public async Task InitAsync()
    {
        try { _allAccounts = await _cashBank.GetAccountsAsync(); }
        catch { _allAccounts = new List<Account>(); }
        RefreshPayAccounts();
        RefreshRepayAccounts();
        await LoadCounterpartiesAsync();
        await LoadStatsAsync();
        await LoadAdvancesAsync();
    }

    private async Task LoadCounterpartiesAsync()
    {
        Counterparties.Clear();
        SelectedCounterparty = null;
        try
        {
            if (CounterpartyType?.Value == "party")
            {
                var paged = await _partyService.GetAllAsync(1, 200);
                foreach (var p in paged.Items)
                    Counterparties.Add(new Counterparty { Id = p.Id, Name = string.IsNullOrEmpty(p.Mobile) ? p.Name : $"{p.Name} ({p.Mobile})" });
            }
            else
            {
                var paged = await _staffService.GetPagedAsync(1, 200, status: "active");
                foreach (var s in paged.Items)
                    Counterparties.Add(new Counterparty { Id = s.Id, StoreId = s.StoreRef?.Id, Name = s.StaffCode.Length > 0 ? $"{s.Name} ({s.StaffCode})" : s.Name });
            }
        }
        catch (Exception ex) { SetError(ex.Message); }
    }

    private async Task LoadStatsAsync()
    {
        try
        {
            var stats = await _advanceService.GetStatsAsync();
            if (stats != null)
            {
                TotalGiven = stats.TotalGiven;
                TotalReturned = stats.TotalReturned;
                TotalPending = stats.TotalPending;
                OpenCount = stats.OpenCount + stats.PartialCount;
            }
        }
        catch { /* stats optional */ }
    }

    [RelayCommand]
    public async Task CreateAsync()
    {
        if (!CanCreate) { SetError("You don't have permission to issue advances."); return; }
        if (SelectedCounterparty == null || string.IsNullOrEmpty(SelectedCounterparty.Id))
        {
            SetError("Please select a staff member or party.");
            return;
        }
        if (Amount <= 0) { SetError("Advance amount must be greater than zero."); return; }
        if (SelectedPayAccount == null)
        {
            SetError("Choose the Cash & Bank account the advance is paid from.");
            return;
        }
        if (SelectedPayAccount.CurrentBalance + 0.001m < Amount)
        {
            SetError($"{SelectedPayAccount.DisplayName} holds only ₹{SelectedPayAccount.CurrentBalance:N2}.");
            return;
        }

        var request = new CreateAdvanceRequest
        {
            CounterpartyType = CounterpartyType?.Value ?? "staff",
            CounterpartyId = SelectedCounterparty.Id,
            CounterpartyName = SelectedCounterparty.Name,
            Amount = Amount,
            PaymentMode = PaymentMode?.Value ?? "cash",
            AccountId = SelectedPayAccount.Id,
            StoreId = SelectedPayAccount.Store?.Id,
            IssueDate = IssueDate.ToString("yyyy-MM-dd"),
            DueDate = DueDate?.ToString("yyyy-MM-dd"),
            Reason = string.IsNullOrWhiteSpace(Reason) ? null : Reason.Trim(),
            Notes = string.IsNullOrWhiteSpace(Notes) ? null : Notes.Trim(),
        };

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
            PaymentMode = RepayMode?.Value ?? "cash",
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
        IssueDate = DateTime.Today;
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

    private async Task LoadAdvancesAsync()
    {
        SetBusy(true, "Loading advances…");
        try
        {
            var paged = await _advanceService.GetPagedAsync(
                CurrentPage, PageSize,
                status: string.IsNullOrEmpty(FilterStatus?.Value) ? null : FilterStatus!.Value,
                counterpartyType: string.IsNullOrEmpty(FilterType?.Value) ? null : FilterType!.Value);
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
    public bool CanExport => _permissions.CanExport(AppModules.CashAdvances);

    public string ExportTitle => "Cash Advances";

    public IReadOnlyList<ExportColumn> ExportColumns { get; } = ExportColumnBuilder.For<CashAdvance>()
        .Text("Type", a => a.TypeLabel)
        .Text("Counterparty", a => a.CounterpartyName)
        .Currency("Amount", a => a.Amount, ExportTotal.Sum)
        .Currency("Returned", a => a.AmountReturned, ExportTotal.Sum)
        .Currency("Pending", a => a.AmountPending, ExportTotal.Sum)
        .Text("Mode", a => a.PaymentMode)
        .Text("Issue Date", a => a.IssueDateLabel)
        .Text("Status", a => a.StatusLabel)
        .Text("Reason", a => a.Reason)
        .Build();

    public IReadOnlyList<(string, string)> ExportFilterSummary()
    {
        var list = new List<(string, string)>();
        if (!string.IsNullOrEmpty(FilterType?.Value)) list.Add(("Type", FilterType.Label));
        if (!string.IsNullOrEmpty(FilterStatus?.Value)) list.Add(("Status", FilterStatus.Label));
        return list;
    }

    public async Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        var paged = await _advanceService.GetPagedAsync(
            page, pageSize,
            status: string.IsNullOrEmpty(FilterStatus?.Value) ? null : FilterStatus!.Value,
            counterpartyType: string.IsNullOrEmpty(FilterType?.Value) ? null : FilterType!.Value);
        return new ExportPage(paged.Items.Cast<object>().ToList(), paged.TotalCount);
    }

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
