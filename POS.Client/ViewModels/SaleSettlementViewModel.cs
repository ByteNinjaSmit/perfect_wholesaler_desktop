using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

/// <summary>One editable money-in leg of a settlement: an account + an amount.</summary>
public partial class SettlementLeg : ObservableObject
{
    [ObservableProperty] private Account? _account;
    [ObservableProperty] private decimal _amount;
}

/// <summary>
/// Drives the "Settlement" tab of the sale viewer: lists the Cash &amp; Bank
/// accounts in the sale's store scope and lets the user receive a full or
/// partial payment against an outstanding credit bill. The receipt can be
/// split across several accounts (e.g. part cash + part UPI); each leg posts a
/// separate Cash &amp; Bank inflow via the sales settle endpoint.
/// </summary>
public partial class SaleSettlementViewModel : BaseViewModel
{
    // Why Save is off (one line under the button), and what stands in place of an empty account list.
    public const string ChooseReceivingAccountReason = "Choose the account that receives the money.";
    public const string ChoosePayingAccountReason = "Choose the account that pays the money.";
    public const string EnterAmountReason = "Enter an amount.";
    public const string OverDueReason = "The amount is more than the outstanding {0}.";
    public const string NoAccountMessage = "No account found. Add one in Cash & Bank.";
    public const string LoadFailedMessage = "Could not load the accounts. {0}";

    private readonly Func<SettleSaleRequest, Task<(bool Success, string Message)>> _settleCall;
    private readonly ICashBankService _cashBank;
    private readonly SaleDetail _sale;
    private readonly Func<Account, bool>? _accountFilter;
    private readonly string? _accountStoreId;

    /// <summary>Raised after a successful settlement so the host can refresh + close.</summary>
    public event Action? Settled;

    public string SaleId => _sale.Id;
    public string BillNo => _sale.BillNo;
    public string CustomerName => _sale.Customer?.Name ?? string.Empty;
    public decimal BillTotal => _sale.BillTotal;
    public decimal PaidAmount => _sale.PaidAmount;

    [ObservableProperty] private decimal _amountDue;

    // Panel captions: the defaults describe a bill; a party settlement overrides them.
    public string OutstandingCaption { get; init; } = "Outstanding on this bill";
    public string TotalCaption { get; init; } = "Bill Total: ";
    public string PaidCaption { get; init; } = "Already Paid: ";

    /// <summary>The reason shown while a leg has no account; a payment out names the paying account.</summary>
    public string ChooseAccountReason { get; init; } = ChooseReceivingAccountReason;

    /// <summary>Host opts in to the F3 "Save &amp; Print" action (it prints the bill after the receipt).</summary>
    [ObservableProperty] private bool _printEnabled;

    /// <summary>True when the receipt was saved with F3 so the host should open the print window.</summary>
    public bool PrintRequested { get; private set; }
    [ObservableProperty] private string _note = string.Empty;

    /// <summary>Cash &amp; Bank accounts in the sale's store scope (leg targets).</summary>
    public ObservableCollection<Account> Accounts { get; } = new();

    /// <summary>Editable payment legs — one row per account/amount.</summary>
    public ObservableCollection<SettlementLeg> Legs { get; } = new();

    /// <summary>Running total across all legs.</summary>
    public decimal TotalEntered => decimal.Round(Legs.Sum(l => l.Amount), 2);

    /// <summary>Due still unallocated after the current legs (never negative for display).</summary>
    public decimal Remaining => decimal.Round(AmountDue - TotalEntered, 2);

    /// <summary>A second+ leg can be added only while there is still due left to allocate.</summary>
    public bool CanAddLeg => Remaining > 0.01m && !HasAccountsProblem;

    /// <summary>No account found, or the list could not be loaded; empty when there are accounts.</summary>
    [ObservableProperty] private string _accountsProblem = string.Empty;
    public bool HasAccountsProblem => AccountsProblem.Length > 0;

    /// <summary>Why Save is off; empty when it can be pressed, and while something is in progress.</summary>
    public string SaveBlockReason => IsBusy ? string.Empty : FindSaveBlock();
    public bool HasSaveBlockReason => SaveBlockReason.Length > 0;

    /// <summary>Retail sale settlement: posts to <c>sales/{id}/settle</c>, accounts of the sale's store.</summary>
    public SaleSettlementViewModel(ISalesService sales, ICashBankService cashBank, SaleDetail sale)
        : this(async req =>
               {
                   var r = await sales.SettleAsync(sale.Id, req);
                   return (r.Success, r.Message);
               },
               cashBank, sale,
               string.IsNullOrWhiteSpace(sale.StoreId) ? null : sale.StoreId,
               accountFilter: null)
    {
    }

    /// <summary>
    /// Generic settlement (e.g. franchise credit): the caller supplies the server call and which
    /// Cash &amp; Bank accounts may receive the money.
    /// </summary>
    public SaleSettlementViewModel(
        Func<SettleSaleRequest, Task<(bool Success, string Message)>> settleCall,
        ICashBankService cashBank,
        SaleDetail sale,
        string? accountStoreId,
        Func<Account, bool>? accountFilter)
    {
        _settleCall = settleCall;
        _cashBank = cashBank;
        _sale = sale;
        _accountStoreId = accountStoreId;
        _accountFilter = accountFilter;
        AmountDue = sale.AmountDue;
        Legs.CollectionChanged += (_, _) => RecalcTotals();
        PropertyChanged += (_, e) => { if (e.PropertyName == nameof(IsBusy)) NotifySaveBlock(); };
    }

    /// <summary>Load the accounts available in the sale's store scope + seed one leg.</summary>
    public async Task LoadAsync()
    {
        SetBusy(true, "Loading accounts…");
        try
        {
            AccountsProblem = string.Empty;
            var accounts = await _cashBank.GetAccountsOrThrowAsync(_accountStoreId, CancellationToken.None);
            Accounts.Clear();
            foreach (var a in accounts.Where(a => a.IsActive && (_accountFilter?.Invoke(a) ?? true)))
                Accounts.Add(a);

            if (Accounts.Count == 0)
            {
                Legs.Clear();
                AccountsProblem = NoAccountMessage;
                return;
            }

            // Seed a single leg for the full due on the cash account this store last
            // deposited into (deposit-account memory), else its own drawer / first cash.
            Legs.Clear();
            var cashAccounts = Accounts.Where(a => a.IsCash).ToList();
            var (lastCashId, _) = DepositAccountPreferenceStore.Get(_accountStoreId);
            AddLeg(DepositAccountSelector.Pick(cashAccounts, lastCashId, _accountStoreId) ?? Accounts.FirstOrDefault(), AmountDue);
        }
        catch (Exception ex)
        {
            Accounts.Clear();
            Legs.Clear();
            AccountsProblem = string.Format(LoadFailedMessage, ex.Message);
        }
        finally { SetBusy(false, string.Empty); }
    }

    [RelayCommand]
    private Task RetryAccountsAsync() => LoadAsync();

    partial void OnAccountsProblemChanged(string value)
    {
        OnPropertyChanged(nameof(HasAccountsProblem));
        OnPropertyChanged(nameof(CanAddLeg));
        AddLegCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Add a leg, wiring change-tracking so totals + CanExecute stay live.</summary>
    private void AddLeg(Account? account, decimal amount)
    {
        var leg = new SettlementLeg { Account = account, Amount = decimal.Round(Math.Max(0, amount), 2) };
        leg.PropertyChanged += OnLegChanged;
        Legs.Add(leg);
    }

    private void OnLegChanged(object? sender, PropertyChangedEventArgs e) => RecalcTotals();

    private void RecalcTotals()
    {
        OnPropertyChanged(nameof(TotalEntered));
        OnPropertyChanged(nameof(Remaining));
        OnPropertyChanged(nameof(CanAddLeg));
        NotifySaveBlock();
        ReceiveCommand.NotifyCanExecuteChanged();
        ReceiveAndPrintCommand.NotifyCanExecuteChanged();
        AddLegCommand.NotifyCanExecuteChanged();
    }

    private void NotifySaveBlock()
    {
        OnPropertyChanged(nameof(SaveBlockReason));
        OnPropertyChanged(nameof(HasSaveBlockReason));
    }

    /// <summary>Add a split leg pre-filled with the remaining due on a fresh account.</summary>
    [RelayCommand(CanExecute = nameof(CanAddLeg))]
    private void AddLeg()
    {
        var remaining = Remaining > 0 ? Remaining : 0;
        // Prefer an account not already used (so a split lands on distinct accounts).
        var used = Legs.Select(l => l.Account?.Id).ToHashSet();
        var next = Accounts.FirstOrDefault(a => !used.Contains(a.Id)) ?? Accounts.FirstOrDefault();
        AddLeg(next, remaining);
    }

    [RelayCommand]
    private void RemoveLeg(SettlementLeg? leg)
    {
        if (leg == null || Legs.Count <= 1) return;
        leg.PropertyChanged -= OnLegChanged;
        Legs.Remove(leg);
    }

    // The one rule for Save: the first thing that is missing, else empty.
    private string FindSaveBlock()
    {
        if (Legs.Count == 0 || Legs.Any(l => l.Account == null)) return ChooseAccountReason;
        if (Legs.Any(l => l.Amount <= 0) || TotalEntered <= 0) return EnterAmountReason;
        return TotalEntered > AmountDue + 0.01m
            ? string.Format(OverDueReason, SessionMoney.Full(AmountDue))
            : string.Empty;
    }

    private bool CanReceive() => FindSaveBlock().Length == 0;

    /// <summary>F2 - save the receipt and close.</summary>
    [RelayCommand(CanExecute = nameof(CanReceive))]
    private Task ReceiveAsync() => SaveAsync(print: false);

    /// <summary>F3 - save the receipt, close, and let the host open the print window.</summary>
    [RelayCommand(CanExecute = nameof(CanReceive))]
    private Task ReceiveAndPrintAsync() => SaveAsync(print: PrintEnabled);

    private async Task SaveAsync(bool print)
    {
        var block = FindSaveBlock();
        if (block.Length > 0) { SetError(block); return; }

        SetBusy(true, "Receiving payment…");
        try
        {
            var request = new SettleSaleRequest
            {
                Note = Note?.Trim() ?? string.Empty,
                Legs = Legs.Select(l => new SettleLeg
                {
                    Amount = decimal.Round(l.Amount, 2),
                    Method = l.Account!.Type,   // cash | bank | upi
                    AccountId = l.Account.Id,
                }).ToList(),
            };
            var result = await _settleCall(request);
            if (result.Success)
            {
                RememberDepositAccounts();
                SetBusy(false, string.Empty);
                PrintRequested = print;
                Settled?.Invoke();
            }
            else { SetError(result.Message); }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { if (IsBusy) SetBusy(false, string.Empty); }
    }

    partial void OnAmountDueChanged(decimal value) => RecalcTotals();

    /// <summary>Remember the cash / UPI-bank accounts this receipt used for the store (next default).</summary>
    private void RememberDepositAccounts()
    {
        var cash = Legs.FirstOrDefault(l => l.Account?.IsCash == true)?.Account?.Id;
        var bank = Legs.FirstOrDefault(l => l.Account != null && !l.Account.IsCash)?.Account?.Id;
        DepositAccountPreferenceStore.Remember(_accountStoreId, cash, bank);
    }
}
