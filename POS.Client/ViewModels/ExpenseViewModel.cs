using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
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

    // First day of the month shown in the monthly stats strip.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MonthLabel), nameof(CanGoNextMonth))]
    [NotifyCanExecuteChangedFor(nameof(NextMonthCommand))]
    private DateTime _selectedMonth = new(POS.Client.Helpers.IstDateTime.Today.Year, POS.Client.Helpers.IstDateTime.Today.Month, 1);

    public string MonthLabel => SelectedMonth.ToString("MMMM yyyy");
    public bool CanGoNextMonth => SelectedMonth < new DateTime(POS.Client.Helpers.IstDateTime.Today.Year, POS.Client.Helpers.IstDateTime.Today.Month, 1);

    partial void OnSelectedMonthChanged(DateTime value)
    {
        if (!_initialized) return;
        _ = LoadAsync();
    }

    [RelayCommand] private void PreviousMonth() => SelectedMonth = SelectedMonth.AddMonths(-1);
    [RelayCommand(CanExecute = nameof(CanGoNextMonth))] private void NextMonth() => SelectedMonth = SelectedMonth.AddMonths(1);
    [RelayCommand] private void CurrentMonth() => SelectedMonth = new DateTime(POS.Client.Helpers.IstDateTime.Today.Year, POS.Client.Helpers.IstDateTime.Today.Month, 1);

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
            Summary = await _expenses.GetSummaryAsync(storeId, SelectedMonth.ToString("yyyy-MM"));
            var result = await _expenses.GetAccountsAsync(
                storeId,
                SelectedStatus?.Value,
                string.IsNullOrWhiteSpace(SearchText) ? null : SearchText.Trim(),
                activeOnly: true);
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

    public bool CanExport => _permissions.CanExport(AppModules.Expenses);

    public string ExportTitle => "Expense Accounts";

    public IReadOnlyList<ExportColumn> ExportColumns { get; } = ExportColumnBuilder.For<ExpenseAccount>()
        .Text("Name", r => r.Name)
        .Text("Category", r => r.Category)
        .Text("Contact", r => r.ContactDisplay)
        .Currency("Opening Bal", r => r.OpeningBalance)
        .Currency("Total Expense", r => r.TotalExpense, ExportTotal.Sum)
        .Currency("Total Paid", r => r.TotalPaid, ExportTotal.Sum)
        .Currency("Outstanding", r => r.CurrentOutstanding, ExportTotal.Sum)
        .Currency("Advance Bal", r => r.AdvanceBalance, ExportTotal.Sum)
        .Text("Status", r => r.StatusLabel)
        .Text("Store", r => r.ScopeLabel)
        .Build();

    public IReadOnlyList<(string, string)> ExportFilterSummary()
    {
        var summary = new List<(string, string)>();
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
    }

    public async Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        if (page > 1) return new ExportPage(Array.Empty<object>(), 0);
        var result = await _expenses.GetAccountsAsync(_exportStoreId, _exportStatus, _exportSearch, activeOnly: true);
        return new ExportPage(result.Data.Cast<object>().ToList(), result.Data.Count);
    }

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
