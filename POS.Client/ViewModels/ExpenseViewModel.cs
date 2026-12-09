using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;
using POS.Client.Views.Expenses;

namespace POS.Client.ViewModels;

/// <summary>
/// Expense screen — payable accounts (vendors/persons owed), running
/// outstanding balances, entries and settlements.
///   Super admin -> store filter (All + Business-level + each store).
///   Store user  -> pinned to own store (own accounts + business-level).
/// </summary>
public partial class ExpenseViewModel : BaseViewModel, IExportableList
{
    private readonly IExpenseService _expenses;
    private readonly ICashBankService _cashBank;
    private readonly IStoreService _storeService;
    private readonly IAuthService _authService;
    private readonly IPermissionService _permissions;
    private readonly ITabularExportService _exporter;

    private bool _initialized;

    [ObservableProperty] private bool _isSuperAdmin;
    [ObservableProperty] private string _scopeLabel = string.Empty;
    [ObservableProperty] private Store? _selectedStore;
    [ObservableProperty] private ExpenseEnums.Option? _selectedStatus;
    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private ExpenseSummary _summary = new();
    [ObservableProperty] private bool _isEmpty;

    // ── Reporting period (drives the period cards and the grid's Expense / Paid / Balance) ──────────
    /// <summary>Preset chips (Today ... All Time); exactly one is active.</summary>
    public IReadOnlyList<DateRangeChip> PresetChips { get; } =
        DateRangePresets.Options.Select(o => new DateRangeChip(o)).ToList();

    /// <summary>The active range; null = all time.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(RangeLabel))]
    private DateRange? _activeRange;

    /// <summary>Month the stepper moves from (first day); follows the range end when a preset is picked.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanGoNextMonth))]
    [NotifyCanExecuteChangedFor(nameof(NextMonthCommand))]
    private DateTime _selectedMonth = DateRangePresets.FirstOfMonth(IstDateTime.Today);

    [ObservableProperty] private bool _isCustomRange;
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(ApplyCustomRangeCommand))] private DateTime? _customFrom;
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(ApplyCustomRangeCommand))] private DateTime? _customTo;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasRangeError))] private string _rangeError = string.Empty;

    public string RangeLabel => DateRangePresets.Format(ActiveRange, IstDateTime.Today);
    public bool HasRangeError => !string.IsNullOrEmpty(RangeError);
    public bool CanGoNextMonth => SelectedMonth < DateRangePresets.FirstOfMonth(IstDateTime.Today);

    partial void OnCustomFromChanged(DateTime? value) => ValidateCustomRange();
    partial void OnCustomToChanged(DateTime? value) => ValidateCustomRange();

    private bool CanApplyCustomRange => CustomFrom.HasValue && CustomTo.HasValue && CustomFrom.Value.Date <= CustomTo.Value.Date;

    private void ValidateCustomRange()
    {
        RangeError = CustomFrom.HasValue && CustomTo.HasValue && !CanApplyCustomRange
            ? "From date must not be after To date."
            : string.Empty;
    }

    private void Highlight(DateRangePreset? preset)
    {
        foreach (var chip in PresetChips) chip.IsActive = preset.HasValue && chip.Preset == preset.Value;
        IsCustomRange = preset == DateRangePreset.Custom;
    }

    /// <summary>Make <paramref name="range"/> the active period and (optionally) reload the screen.</summary>
    private Task ApplyRangeAsync(DateRange? range, DateRangePreset? preset, bool reload = true)
    {
        ActiveRange = range;
        SelectedMonth = DateRangePresets.FirstOfMonth(range?.To ?? IstDateTime.Today);
        Highlight(preset);
        if (preset != DateRangePreset.Custom)
        {
            CustomFrom = range?.From;
            CustomTo = range?.To;
        }
        return reload && _initialized ? LoadAsync() : Task.CompletedTask;
    }

    [RelayCommand]
    private async Task SelectPresetAsync(DateRangeChip? chip)
    {
        if (chip == null) return;
        if (chip.Preset == DateRangePreset.Custom)
        {
            // Reveal the pickers pre-filled with the current range; nothing loads until Apply.
            CustomFrom ??= ActiveRange?.From ?? IstDateTime.Today;
            CustomTo ??= ActiveRange?.To ?? IstDateTime.Today;
            Highlight(DateRangePreset.Custom);
            return;
        }
        await ApplyRangeAsync(DateRangePresets.Resolve(chip.Preset, IstDateTime.Today), chip.Preset);
    }

    [RelayCommand(CanExecute = nameof(CanApplyCustomRange))]
    private Task ApplyCustomRangeAsync() =>
        ApplyRangeAsync(new DateRange(CustomFrom!.Value.Date, CustomTo!.Value.Date), DateRangePreset.Custom);

    private Task ShowMonthAsync(DateTime month) =>
        ApplyRangeAsync(DateRangePresets.ForMonth(month, IstDateTime.Today), DateRangePresets.PresetForMonth(month, IstDateTime.Today));

    [RelayCommand] private Task PreviousMonthAsync() => ShowMonthAsync(SelectedMonth.AddMonths(-1));
    [RelayCommand(CanExecute = nameof(CanGoNextMonth))] private Task NextMonthAsync() => ShowMonthAsync(SelectedMonth.AddMonths(1));
    [RelayCommand] private Task CurrentMonthAsync() => ShowMonthAsync(IstDateTime.Today);

    public ObservableCollection<Store> Stores { get; } = new();
    public ObservableCollection<ExpenseAccount> Accounts { get; } = new();
    public System.Collections.Generic.IReadOnlyList<ExpenseEnums.Option> StatusOptions =>
        ExpenseEnums.AccountStatusFilterOptions;

    public bool CanCreate => _permissions.CanCreate(AppModules.Expenses);
    public bool CanUpdate => _permissions.CanUpdate(AppModules.Expenses);
    public bool CanDelete => _permissions.CanDelete(AppModules.Expenses);

    public ExpenseViewModel(
        IExpenseService expenses,
        ICashBankService cashBank,
        IStoreService storeService,
        IAuthService authService,
        IPermissionService permissions,
        ITabularExportService exporter)
    {
        _expenses = expenses;
        _cashBank = cashBank;
        _storeService = storeService;
        _authService = authService;
        _permissions = permissions;
        _exporter = exporter;
        _selectedStatus = ExpenseEnums.AccountStatusFilterOptions[0];
        // Opens on the running month, as before.
        _ = ApplyRangeAsync(DateRangePresets.Resolve(DateRangePreset.ThisMonth, IstDateTime.Today), DateRangePreset.ThisMonth, reload: false);
    }

    [RelayCommand]
    public async Task InitAsync()
    {
        if (_initialized) { await LoadAsync(); return; }

        var user = _authService.CurrentUser;
        IsSuperAdmin = user != null && string.IsNullOrEmpty(user.StoreId);

        if (IsSuperAdmin)
        {
            Stores.Clear();
            Stores.Add(new Store { Id = string.Empty, Name = "All Stores" });
            Stores.Add(new Store { Id = "null", Name = "Business (Global)" });
            try
            {
                foreach (var s in await _storeService.GetAllAsync()) Stores.Add(s);
            }
            catch (Exception ex) { SetError($"Failed to load stores: {ex.Message}"); }
            SelectedStore = Stores[0];
        }
        else
        {
            ScopeLabel = string.IsNullOrWhiteSpace(user?.StoreName) ? "My Store" : user!.StoreName!;
        }

        _initialized = true;
        await LoadAsync();
    }

    partial void OnSelectedStoreChanged(Store? value)
    {
        if (!_initialized) return;
        _ = LoadAsync();
    }

    partial void OnSelectedStatusChanged(ExpenseEnums.Option? value)
    {
        if (!_initialized) return;
        _ = LoadAsync();
    }

    // Resolve the storeId param for the API from the current scope.
    // "" → all (omitted), "null" → business-level, else the store id.
    private string? ScopedStoreId()
    {
        if (!IsSuperAdmin) return _authService.CurrentUser?.StoreId;
        var id = SelectedStore?.Id;
        return string.IsNullOrEmpty(id) ? null : id;
    }

    [RelayCommand]
    public Task RefreshAsync() => LoadAsync();

    [RelayCommand]
    public Task SearchAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        SetBusy(true, "Loading expenses…");
        try
        {
            var storeId = ScopedStoreId();
            Summary = await _expenses.GetSummaryAsync(storeId, ActiveRange);
            var result = await _expenses.GetAccountsAsync(
                storeId,
                SelectedStatus?.Value,
                string.IsNullOrWhiteSpace(SearchText) ? null : SearchText.Trim(),
                activeOnly: true,
                range: ActiveRange);
            Accounts.Clear();
            foreach (var a in result.Data) Accounts.Add(a);
            IsEmpty = Accounts.Count == 0;
        }
        catch (Exception ex)
        {
            SetError($"Failed to load expenses: {ex.Message}");
            IsEmpty = Accounts.Count == 0;
        }
        finally { SetBusy(false, string.Empty); }
    }

    [RelayCommand]
    private async Task AddAccountAsync()
    {
        if (!CanCreate) { DialogService.Warning("You don't have permission.", "Access Denied"); return; }
        var dlg = new ExpenseAccountWindow(_expenses, _storeService, IsSuperAdmin, ScopedStoreId(), null)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        if (dlg.ShowDialog() == true) await LoadAsync();
    }

    [RelayCommand]
    private async Task EditAccountAsync(ExpenseAccount? account)
    {
        if (account == null) return;
        if (!CanUpdate) { DialogService.Warning("You don't have permission.", "Access Denied"); return; }
        var dlg = new ExpenseAccountWindow(_expenses, _storeService, IsSuperAdmin, ScopedStoreId(), account)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        if (dlg.ShowDialog() == true) await LoadAsync();
    }

    [RelayCommand]
    private async Task OpenAccountAsync(ExpenseAccount? account)
    {
        if (account == null) return;
        var dlg = new ExpenseAccountDetailWindow(_expenses, _cashBank, account, CanCreate, CanDelete)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        dlg.ShowDialog();
        // Detail window may have added entries/settlements — always refresh totals.
        await LoadAsync();
    }

    [RelayCommand]
    private async Task SettleAsync(ExpenseAccount? account)
    {
        if (account == null) return;
        if (!CanCreate) { DialogService.Warning("You don't have permission.", "Access Denied"); return; }
        if (account.CurrentOutstanding <= 0)
        {
            DialogService.Info("This account has no outstanding balance to settle.", "Expense");
            return;
        }
        var dlg = new SettlementWindow(_expenses, _cashBank, account)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        if (dlg.ShowDialog() == true) await LoadAsync();
    }

    [RelayCommand]
    private async Task DeleteAccountAsync(ExpenseAccount? account)
    {
        if (account == null) return;
        if (!CanDelete) { DialogService.Warning("You don't have permission.", "Access Denied"); return; }
        if (!DialogService.Confirm(
                $"Delete expense account \"{account.Name}\"? This is only possible if it has no expense history.",
                "Confirm"))
            return;
        SetBusy(true, "Working…");
        try
        {
            await _expenses.DeleteAccountAsync(account.Id);
            await LoadAsync();
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    // ── Export (Excel / PDF) ───────────────────────────────────────────
    private string? _exportStoreId;
    private string? _exportStatus;
    private string? _exportSearch;
    private string? _exportStoreName;
    private DateRange? _exportRange;
    private string _exportRangeLabel = string.Empty;

    public bool CanExport => _permissions.CanExport(AppModules.Expenses);

    public string ExportTitle => "Expense Accounts";

    public IReadOnlyList<ExportColumn> ExportColumns { get; } = ExportColumnBuilder.For<ExpenseAccount>()
        .Text("Name", r => r.Name)
        .Text("Category", r => r.Category)
        .Text("Contact", r => r.ContactDisplay)
        .Currency("Opening Bal", r => r.OpeningBalance)
        .Currency("Expense", r => r.ListExpense, ExportTotal.Sum)
        .Currency("Paid", r => r.ListPaid, ExportTotal.Sum)
        .Currency("Outstanding", r => r.ListOutstanding, ExportTotal.Sum)
        .Currency("Advance Bal", r => r.ListCredit, ExportTotal.Sum)
        .Text("Status", r => r.StatusLabel)
        .Text("Store", r => r.ScopeLabel)
        .Build();

    public IReadOnlyList<(string, string)> ExportFilterSummary()
    {
        var summary = new List<(string, string)> { ("Period", _exportRangeLabel) };
        if (!string.IsNullOrWhiteSpace(_exportStoreName)) summary.Add(("Store", _exportStoreName));
        if (!string.IsNullOrWhiteSpace(_exportStatus)) summary.Add(("Status", _exportStatus));
        if (!string.IsNullOrWhiteSpace(_exportSearch)) summary.Add(("Search", _exportSearch));
        return summary;
    }

    public void BeginExport()
    {
        _exportStoreId = ScopedStoreId();
        _exportStatus = SelectedStatus?.Value;
        _exportSearch = string.IsNullOrWhiteSpace(SearchText) ? null : SearchText.Trim();
        _exportStoreName = IsSuperAdmin ? SelectedStore?.Name : ScopeLabel;
        _exportRange = ActiveRange;
        _exportRangeLabel = RangeLabel;
    }

    public async Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        if (page > 1) return new ExportPage(Array.Empty<object>(), 0);
        var result = await _expenses.GetAccountsAsync(_exportStoreId, _exportStatus, _exportSearch, activeOnly: true, range: _exportRange);
        return new ExportPage(result.Data.Cast<object>().ToList(), result.Data.Count);
    }

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
