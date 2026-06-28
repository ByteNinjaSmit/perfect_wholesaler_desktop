using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.Views.Cash;

namespace POS.Client.ViewModels;

/// <summary>
/// Cash &amp; Bank screen — accounts (cash drawer / bank / UPI), balances,
/// money adjust, transfer, and per-account statement.
///   Super admin -> store filter (All + each store).
///   Store user  -> pinned to own store (own drawer + business-level accounts).
/// </summary>
public partial class CashBankViewModel : BaseViewModel
{
    private readonly ICashBankService _cashBank;
    private readonly IStoreService _storeService;
    private readonly IAuthService _authService;
    private readonly IPermissionService _permissions;

    private bool _initialized;

    [ObservableProperty] private bool _isSuperAdmin;
    [ObservableProperty] private string _scopeLabel = string.Empty;
    [ObservableProperty] private Store? _selectedStore;
    [ObservableProperty] private CashBankSummary _summary = new();
    [ObservableProperty] private bool _isEmpty;

    public ObservableCollection<Store> Stores { get; } = new();
    public ObservableCollection<Account> Accounts { get; } = new();

    public bool CanCreate => _permissions.CanCreate(AppModules.CashBank);
    public bool CanUpdate => _permissions.CanUpdate(AppModules.CashBank);
    public bool CanDelete => _permissions.CanDelete(AppModules.CashBank);

    public CashBankViewModel(
        ICashBankService cashBank,
        IStoreService storeService,
        IAuthService authService,
        IPermissionService permissions)
    {
        _cashBank = cashBank;
        _storeService = storeService;
        _authService = authService;
        _permissions = permissions;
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

    // Resolve the storeId param for the API from the current scope.
    private string? ScopedStoreId()
    {
        if (!IsSuperAdmin) return _authService.CurrentUser?.StoreId;
        return string.IsNullOrEmpty(SelectedStore?.Id) ? null : SelectedStore!.Id;
    }

    [RelayCommand]
    public Task RefreshAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        SetBusy(true, "Loading accounts…");
        try
        {
            var storeId = ScopedStoreId();
            Summary = await _cashBank.GetSummaryAsync(storeId);
            var accounts = await _cashBank.GetAccountsAsync(storeId);
            Accounts.Clear();
            foreach (var a in accounts) Accounts.Add(a);
            IsEmpty = Accounts.Count == 0;
        }
        catch (Exception ex)
        {
            SetError($"Failed to load Cash & Bank: {ex.Message}");
            IsEmpty = Accounts.Count == 0;
        }
        finally { SetBusy(false, string.Empty); }
    }

    [RelayCommand]
    private async Task AddAccountAsync()
    {
        if (!CanCreate) { DialogService.Warning("You don't have permission.", "Access Denied"); return; }
        var dlg = new AccountWindow(_cashBank, _storeService, IsSuperAdmin, ScopedStoreId(), null)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        if (dlg.ShowDialog() == true) await LoadAsync();
    }

    [RelayCommand]
    private async Task EditAccountAsync(Account? account)
    {
        if (account == null) return;
        if (!CanUpdate) { DialogService.Warning("You don't have permission.", "Access Denied"); return; }
        var dlg = new AccountWindow(_cashBank, _storeService, IsSuperAdmin, ScopedStoreId(), account)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        if (dlg.ShowDialog() == true) await LoadAsync();
    }

    [RelayCommand]
    private async Task AdjustMoneyAsync(Account? account)
    {
        if (account == null) return;
        if (!CanUpdate) { DialogService.Warning("You don't have permission.", "Access Denied"); return; }
        var dlg = new AdjustMoneyWindow(_cashBank, account)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        if (dlg.ShowDialog() == true) await LoadAsync();
    }

    [RelayCommand]
    private async Task TransferAsync()
    {
        if (!CanUpdate) { DialogService.Warning("You don't have permission.", "Access Denied"); return; }
        if (Accounts.Count < 2) { DialogService.Warning("Need at least two accounts to transfer.", "Cash & Bank"); return; }
        var dlg = new TransferWindow(_cashBank, new List<Account>(Accounts))
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        if (dlg.ShowDialog() == true) await LoadAsync();
    }

    [RelayCommand]
    private void ViewStatement(Account? account)
    {
        if (account == null) return;
        new StatementWindow(_cashBank, account)
        {
            Owner = System.Windows.Application.Current.MainWindow
        }.ShowDialog();
    }

    [RelayCommand]
    private async Task DeleteAccountAsync(Account? account)
    {
        if (account == null) return;
        if (!CanDelete) { DialogService.Warning("You don't have permission.", "Access Denied"); return; }
        if (account.IsSystem) { DialogService.Warning("The cash-in-hand account cannot be deleted.", "Cash & Bank"); return; }
        if (!DialogService.Confirm($"Deactivate account \"{account.Name}\"? Its statement history is kept.", "Confirm"))
            return;
        SetBusy(true, "Working…");
        try
        {
            await _cashBank.DeleteAccountAsync(account.Id);
            await LoadAsync();
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }
}
