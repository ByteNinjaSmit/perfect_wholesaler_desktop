using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

/// <summary>One account's balance before and after the exchange being typed.</summary>
public sealed record BalancePreview(string Name, decimal Current, decimal After)
{
    public bool IsShort => After < 0m;
    public string Text => $"{Name}:  ₹{Current:N2}  →  ₹{After:N2}";
}

/// <summary>New cash ↔ online exchange: direction, amount, the two accounts and the live balances.</summary>
public partial class ExchangeFormViewModel : BaseViewModel
{
    private const string Title = "New Exchange";
    private const string HeadOfficeLabel = "Head Office";
    private const string NoCashAccount = "No cash account for this store. Add one in Cash & Bank.";
    private const string NoOnlineAccount = "No UPI / bank account for this store. Add one in Cash & Bank.";

    private readonly ICashExchangeService _exchanges;
    private readonly IStoreService _stores;
    private readonly string? _preStore;
    private int _accountRequest;

    public ExchangeFormViewModel(
        ICashExchangeService exchanges, IStoreService stores, bool isHeadOffice, string? preStore,
        string storeName = "")
    {
        StoreName = storeName;
        _exchanges = exchanges;
        _stores = stores;
        IsHeadOffice = isHeadOffice;
        _preStore = preStore;
    }

    public bool IsHeadOffice { get; }
    /// <summary>A store user's own store, shown as fixed text.</summary>
    public string StoreName { get; }
    /// <summary>The store has no account of one of the two kinds; empty otherwise.</summary>
    public string MissingAccount { get; private set; } = string.Empty;

    [ObservableProperty] private IReadOnlyList<Store> _storeOptions = Array.Empty<Store>();
    [ObservableProperty] private Store? _selectedStore;
    [ObservableProperty] private IReadOnlyList<Account> _cashAccounts = Array.Empty<Account>();
    [ObservableProperty] private IReadOnlyList<Account> _onlineAccounts = Array.Empty<Account>();
    [ObservableProperty] private Account? _selectedCash;
    [ObservableProperty] private Account? _selectedOnline;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(IsCashToOnline))] private bool _isOnlineToCash = true;
    [ObservableProperty] private string _amountText = string.Empty;
    [ObservableProperty] private string _partyName = string.Empty;
    [ObservableProperty] private string _partyMobile = string.Empty;
    [ObservableProperty] private string _onlineRef = string.Empty;
    [ObservableProperty] private string _notes = string.Empty;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasLoadError))] private string _loadError = string.Empty;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CanSave))] [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private bool _isSaving;

    public bool IsCashToOnline
    {
        get => !IsOnlineToCash;
        set => IsOnlineToCash = !value;
    }

    public bool HasLoadError => LoadError.Length > 0;

    private decimal Amount => MoneyText.TryRead(AmountText, out var amount) ? amount : 0m;

    public BalancePreview? CashPreview => Preview(SelectedCash, IsOnlineToCash ? -Amount : Amount);
    public BalancePreview? OnlinePreview => Preview(SelectedOnline, IsOnlineToCash ? Amount : -Amount);

    private static BalancePreview? Preview(Account? account, decimal change) =>
        account == null ? null : new BalancePreview(account.Name, account.CurrentBalance, account.CurrentBalance + change);

    /// <summary>Why the exchange cannot be saved; empty when it can.</summary>
    public string Problem
    {
        get
        {
            if (IsHeadOffice && SelectedStore == null) return "Choose the store.";
            if (IsLoading) return "Loading accounts…";
            if (HasLoadError) return "The accounts could not be loaded.";
            if (MissingAccount.Length > 0) return MissingAccount;
            if (!MoneyText.TryRead(AmountText, out var amount)) return "Enter a valid amount (at most 2 decimals).";
            if (amount <= 0m) return "Enter the amount.";
            if (SelectedCash == null) return "Choose the cash account.";
            if (SelectedOnline == null) return "Choose the online account.";
            var paying = IsOnlineToCash ? CashPreview! : OnlinePreview!;
            return paying.IsShort ? $"{paying.Name} has only ₹{paying.Current:N2}." : string.Empty;
        }
    }

    public bool CanSave => !IsSaving && Problem.Length == 0;

    public Action<string, string> ShowError { get; set; } = DialogService.Error;

    /// <summary>Raised after a successful save: the window closes.</summary>
    public event EventHandler? Saved;

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (!IsHeadOffice)
        {
            await LoadAccountsAsync();
            return;
        }
        if (StoreOptions.Count > 0) return;
        LoadError = string.Empty;
        try
        {
            var stores = new List<Store>(await _stores.GetAllAsync()) { new() { Id = string.Empty, Name = HeadOfficeLabel } };
            StoreOptions = stores;
            // The store the list is filtered on, else the first one.
            SelectedStore = stores.FirstOrDefault(s => s.Id == _preStore) ?? stores[0];
        }
        catch (Exception ex) { LoadError = $"Failed to load stores: {ex.Message}"; }
        Recalculate();
    }

    [RelayCommand]
    private Task RetryAsync() => IsHeadOffice && StoreOptions.Count == 0 ? LoadAsync() : LoadAccountsAsync();

    private string? StoreId
    {
        get
        {
            if (!IsHeadOffice) return _preStore;
            return string.IsNullOrEmpty(SelectedStore?.Id) ? null : SelectedStore!.Id;
        }
    }

    private async Task LoadAccountsAsync()
    {
        var request = ++_accountRequest;
        var storeId = StoreId;
        // A reload after a failed save keeps the accounts the user had chosen.
        var (cashId, onlineId) = (SelectedCash?.Id, SelectedOnline?.Id);
        IsLoading = true;
        LoadError = string.Empty;
        CashAccounts = OnlineAccounts = Array.Empty<Account>();
        SelectedCash = SelectedOnline = null;
        MissingAccount = string.Empty;
        Recalculate();
        try
        {
            var accounts = await _exchanges.GetAccountsAsync(storeId);
            if (request != _accountRequest) return;
            CashAccounts = accounts.Cash;
            OnlineAccounts = accounts.Online;
            // The server lists the store's own accounts first.
            SelectedCash = accounts.Cash.FirstOrDefault(a => a.Id == cashId) ?? accounts.Cash.FirstOrDefault();
            SelectedOnline = accounts.Online.FirstOrDefault(a => a.Id == onlineId) ?? accounts.Online.FirstOrDefault();
            MissingAccount = accounts.Cash.Count == 0 ? NoCashAccount
                : accounts.Online.Count == 0 ? NoOnlineAccount : string.Empty;
        }
        catch (Exception ex)
        {
            if (request == _accountRequest) LoadError = $"Failed to load accounts: {ex.Message}";
        }
        finally
        {
            if (request == _accountRequest)
            {
                IsLoading = false;
                Recalculate();
            }
        }
    }

    partial void OnSelectedStoreChanged(Store? value) => _ = LoadAccountsAsync();
    partial void OnSelectedCashChanged(Account? value) => Recalculate();
    partial void OnSelectedOnlineChanged(Account? value) => Recalculate();
    partial void OnIsOnlineToCashChanged(bool value) => Recalculate();
    partial void OnAmountTextChanged(string value) => Recalculate();

    private void Recalculate()
    {
        OnPropertyChanged(nameof(MissingAccount));
        OnPropertyChanged(nameof(CashPreview));
        OnPropertyChanged(nameof(OnlinePreview));
        OnPropertyChanged(nameof(Problem));
        OnPropertyChanged(nameof(CanSave));
        SaveCommand.NotifyCanExecuteChanged();
    }

    public CreateExchangeRequest BuildRequest() => new()
    {
        Direction = IsOnlineToCash ? CashEnums.ExchangeOnlineToCash : CashEnums.ExchangeCashToOnline,
        Amount = Amount,
        OnlineMode = CashEnums.OnlineModeFor(SelectedOnline!.Type),
        StoreId = StoreId,
        CashAccountId = SelectedCash!.Id,
        OnlineAccountId = SelectedOnline.Id,
        PartyName = Blank(PartyName),
        PartyMobile = Blank(PartyMobile),
        OnlineRef = Blank(OnlineRef),
        Notes = Blank(Notes),
    };

    private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    [RelayCommand(CanExecute = nameof(CanSave))]
    private Task SaveAsync() => RunExclusiveAsync(async () =>
    {
        if (!CanSave) return;
        var saved = false;
        IsSaving = true;
        try
        {
            await _exchanges.CreateAsync(BuildRequest());
            saved = true;
        }
        catch (Exception ex)
        {
            ShowError(ex.Message, Title);
            // Balances may be what changed: show the current ones.
            await LoadAccountsAsync();
        }
        finally { IsSaving = false; }

        // Raised once saving has ended, so the window may close.
        if (saved) Saved?.Invoke(this, EventArgs.Empty);
    });
}
