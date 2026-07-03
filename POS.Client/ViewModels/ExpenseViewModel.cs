using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.Views.Expenses;

namespace POS.Client.ViewModels;

/// <summary>
/// Expense screen — payable accounts (vendors/persons owed), running
/// outstanding balances, entries and settlements.
///   Super admin -> store filter (All + Business-level + each store).
///   Store user  -> pinned to own store (own accounts + business-level).
/// </summary>
public partial class ExpenseViewModel : BaseViewModel
{
    private readonly IExpenseService _expenses;
    private readonly ICashBankService _cashBank;
    private readonly IStoreService _storeService;
    private readonly IAuthService _authService;
    private readonly IPermissionService _permissions;

    private bool _initialized;

    [ObservableProperty] private bool _isSuperAdmin;
    [ObservableProperty] private string _scopeLabel = string.Empty;
    [ObservableProperty] private Store? _selectedStore;
    [ObservableProperty] private ExpenseEnums.Option? _selectedStatus;
    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private ExpenseSummary _summary = new();
    [ObservableProperty] private bool _isEmpty;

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
        IPermissionService permissions)
    {
        _expenses = expenses;
        _cashBank = cashBank;
        _storeService = storeService;
        _authService = authService;
        _permissions = permissions;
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
            Summary = await _expenses.GetSummaryAsync(storeId);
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
}
