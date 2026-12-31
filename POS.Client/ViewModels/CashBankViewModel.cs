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
using POS.Client.Views.Cash;

namespace POS.Client.ViewModels;

/// <summary>
/// Cash &amp; Bank screen — accounts (cash drawer / bank / UPI), balances,
/// money adjust, transfer, and per-account statement.
///   Head office -> owner filter (All, Central, warehouse, each store).
///   Store user  -> pinned to own store's accounts, no filter.
/// </summary>
public partial class CashBankViewModel : BaseViewModel, IExportableList
{
    private readonly ICashBankService _cashBank;
    private readonly IStoreService _storeService;
    private readonly IWarehouseService _warehouseService;
    private readonly IAuthService _authService;
    private readonly IPermissionService _permissions;
    private readonly ITabularExportService _exporter;
    private readonly INavigationService _navigation;

    private bool _initialized;

    [ObservableProperty] private bool _isSuperAdmin;
    [ObservableProperty] private string _scopeLabel = string.Empty;
    // Bound by CashBankView as Stores / SelectedStore; the entries are account owners.
    [ObservableProperty] private AccountOwnerOption? _selectedStore;
    [ObservableProperty] private CashBankSummary _summary = new();
    [ObservableProperty] private bool _isEmpty;

    public ObservableCollection<AccountOwnerOption> Stores { get; } = new();
    public ObservableCollection<Account> Accounts { get; } = new();

    /// <summary>Raised so the view can show the read-only details window.</summary>
    public event Action<RecordDetails>? DetailsRequested;

    public bool CanCreate => _permissions.CanCreate(AppModules.CashBank);
    public bool CanUpdate => _permissions.CanUpdate(AppModules.CashBank);
    public bool CanDelete => _permissions.CanDelete(AppModules.CashBank);

    public CashBankViewModel(
        ICashBankService cashBank,
        IStoreService storeService,
        IAuthService authService,
        IPermissionService permissions,
        ITabularExportService exporter,
        INavigationService navigation,
        IWarehouseService warehouseService)
    {
        _cashBank = cashBank;
        _storeService = storeService;
        _warehouseService = warehouseService;
        _authService = authService;
        _permissions = permissions;
        _exporter = exporter;
        _navigation = navigation;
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
            Stores.Add(AccountOwnerOption.All);
            foreach (var option in await AccountOwnerOptions.LoadAsync(_storeService, _warehouseService, SetError))
                Stores.Add(option);
            SelectedStore = Stores[0];
        }
        else
        {
            ScopeLabel = string.IsNullOrWhiteSpace(user?.StoreName) ? "My Store" : user!.StoreName!;
        }

        _initialized = true;
        await LoadAsync();
    }

    partial void OnSelectedStoreChanged(AccountOwnerOption? value)
    {
        if (!_initialized) return;
        _ = LoadAsync();
    }

    // What the list, the totals and the export are filtered to.
    private AccountListFilter CurrentFilter() =>
        IsSuperAdmin
            ? (SelectedStore ?? AccountOwnerOption.All).ToFilter()
            : new AccountListFilter(_authService.CurrentUser?.StoreId);

    // A store user sees head office accounts shared with their store: they use them but do not change them.
    private bool MayChange(Account account) => IsSuperAdmin || account.OwnerKind == AccountOwnerKind.Store;

    /// <summary>Says why and returns false for an account only head office may change.</summary>
    private bool RequireMayChange(Account account)
    {
        if (MayChange(account)) return true;
        DialogService.Warning(CashEnums.HeadOfficeOnlyMessage, "Cash & Bank");
        return false;
    }

    private AccountWindow NewAccountWindow(Account? account) =>
        new(_cashBank, _storeService, _warehouseService, IsSuperAdmin,
            _authService.CurrentUser?.StoreId, SelectedStore, account)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };

    [RelayCommand]
    public Task RefreshAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        SetBusy(true, "Loading accounts…");
        try
        {
            var filter = CurrentFilter();
            Summary = await _cashBank.GetSummaryAsync(filter);
            var accounts = await _cashBank.ListAccountsAsync(filter);
            Accounts.Clear();
            foreach (var a in accounts)
            {
                a.IsChangeLocked = !MayChange(a);
                Accounts.Add(a);
            }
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
        var dlg = NewAccountWindow(null);
        if (dlg.ShowDialog() == true) await LoadAsync();
    }

    [RelayCommand]
    private async Task EditAccountAsync(Account? account)
    {
        if (account == null) return;
        if (!CanUpdate) { DialogService.Warning("You don't have permission.", "Access Denied"); return; }
        if (!RequireMayChange(account)) return;
        var dlg = NewAccountWindow(account);
        if (dlg.ShowDialog() == true) await LoadAsync();
    }

    [RelayCommand]
    private async Task AdjustMoneyAsync(Account? account)
    {
        if (account == null) return;
        if (!CanUpdate) { DialogService.Warning("You don't have permission.", "Access Denied"); return; }
        if (!RequireMayChange(account)) return;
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

    /// <summary>Open Change Bill Payments (needs the update permission).</summary>
    [RelayCommand]
    private void ChangeBillPayments() => _navigation.NavigateTo(PaymentCorrectionConstants.NavKey);

    /// <summary>Read-only details of an account (double-click / Enter on its row).</summary>
    [RelayCommand]
    private void ViewAccount(Account? account)
    {
        if (account != null) DetailsRequested?.Invoke(RecordDetailsBuilder.ForAccount(account));
    }

    [RelayCommand]
    private void ViewStatement(Account? account)
    {
        if (account == null) return;
        new StatementWindow(_cashBank, account, _exporter, _permissions)
        {
            Owner = System.Windows.Application.Current.MainWindow
        }.ShowDialog();
    }

    [RelayCommand]
    private async Task DeleteAccountAsync(Account? account)
    {
        if (account == null) return;
        if (!CanDelete) { DialogService.Warning("You don't have permission.", "Access Denied"); return; }
        if (!RequireMayChange(account)) return;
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

    // ── Export (Excel / PDF) ───────────────────────────────────────────
    public bool CanExport => _permissions.CanExport(AppModules.CashBank);

    public string ExportTitle => "Cash & Bank Accounts";

    public IReadOnlyList<ExportColumn> ExportColumns { get; } = ExportColumnBuilder.For<Account>()
        .Text("Account", a => a.Name)
        .Text("Type", a => a.TypeLabel)
        .Text("Details", a => a.DisplayName)
        .Text("Belongs to", a => a.OwnerText)
        .Currency("Balance", a => a.CurrentBalance, ExportTotal.Sum)
        .Build();

    public IReadOnlyList<(string, string)> ExportFilterSummary()
    {
        var list = new List<(string, string)>();
        if (IsSuperAdmin && SelectedStore != null) list.Add(("Belongs to", SelectedStore.Name));
        else if (!string.IsNullOrEmpty(ScopeLabel)) list.Add(("Store", ScopeLabel));
        return list;
    }

    public async Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        if (page > 1) return new ExportPage(Array.Empty<object>(), Accounts.Count);
        var accounts = await _cashBank.ListAccountsAsync(CurrentFilter());
        return new ExportPage(accounts.Cast<object>().ToList(), accounts.Count);
    }

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
