using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

/// <summary>Pay (fully or partly) one generated salary from a Cash &amp; Bank account.</summary>
public partial class PaySalaryViewModel : BaseViewModel
{
    private const decimal AmountTolerance = 0.01m;

    private readonly IStaffService _staffService;
    private readonly ICashBankService _cashBank;
    private readonly SalaryBoardRow _row;
    private List<Account> _allAccounts = new();

    public string StaffName => _row.Staff.Name;
    public string PeriodLabel => _row.PeriodLabel;
    public decimal NetPayable => _row.Amount;
    public decimal AmountPaid => _row.AmountPaid;
    public decimal AmountDue => _row.AmountDue;
    /// <summary>Nothing to hand over: the call only settles the advance / incentive.</summary>
    public bool IsSettleOnly => _row.AmountDue <= 0;
    public bool ShowMoneyFields => !IsSettleOnly;
    public string ConfirmLabel => IsSettleOnly ? "Settle ₹0" : "Pay";

    [ObservableProperty] private decimal _amount;
    [ObservableProperty] private StaffEnums.Option? _payMode;
    [ObservableProperty] private Account? _selectedAccount;
    [ObservableProperty] private DateTime? _payDate = IstDateTime.Today;
    [ObservableProperty] private string _transactionId = string.Empty;
    [ObservableProperty] private string _note = string.Empty;
    [ObservableProperty] private string _accountHint = string.Empty;

    public ObservableCollection<Account> Accounts { get; } = new();
    public IReadOnlyList<StaffEnums.Option> PayModeOptions => StaffEnums.PayModeOptions;

    /// <summary>Yes / no question (message, title); replaceable for tests.</summary>
    public Func<string, string, bool> Confirm { get; set; } = DialogService.Confirm;

    /// <summary>Raised after the payment is recorded; the window closes with OK.</summary>
    public event Action? Completed;

    public PaySalaryViewModel(IStaffService staffService, ICashBankService cashBank, SalaryBoardRow row)
    {
        _staffService = staffService;
        _cashBank = cashBank;
        _row = row;
        _amount = row.AmountDue;
        _payMode = StaffEnums.PayModeOptions.FirstOrDefault();
    }

    [RelayCommand]
    public async Task InitAsync()
    {
        try { _allAccounts = await _cashBank.GetAccountsAsync(); }
        catch { _allAccounts = new List<Account>(); }
        RefreshAccounts();
    }

    partial void OnPayModeChanged(StaffEnums.Option? value) => RefreshAccounts();

    /// <summary>Cash is paid from a cash drawer; every other mode from a bank / UPI account.</summary>
    public static List<Account> AccountsFor(IEnumerable<Account> accounts, string payMode, string? storeId) =>
        accounts.Where(a => payMode == CashEnums.AccountCash
                ? a.Type == CashEnums.AccountCash
                : a.Type is CashEnums.AccountBank or CashEnums.AccountUpi)
            .Where(a => DepositAccountSelector.InScope(a, storeId))
            .ToList();

    private void RefreshAccounts()
    {
        var list = AccountsFor(_allAccounts, PayMode?.Value ?? CashEnums.AccountCash, _row.Staff.StoreId);
        Accounts.Clear();
        foreach (var a in list) Accounts.Add(a);
        SelectedAccount = DepositAccountSelector.Pick(list, null, _row.Staff.StoreId);
        AccountHint = list.Count > 0 ? string.Empty : "No matching Cash & Bank account for this payment mode.";
    }

    public PaySalaryRequest BuildRequest() => new()
    {
        PaymentMode = PayMode?.Value ?? CashEnums.AccountCash,
        Amount = IsSettleOnly ? null : Amount,
        AccountId = IsSettleOnly ? null : SelectedAccount?.Id,
        PaidAt = PaidAtOrNull(PayDate),
        TransactionId = string.IsNullOrWhiteSpace(TransactionId) ? null : TransactionId.Trim(),
        Note = string.IsNullOrWhiteSpace(Note) ? null : Note.Trim(),
    };

    /// <summary>Today is stamped by the server; only a back-dated payment sends its date.</summary>
    public static string? PaidAtOrNull(DateTime? date) =>
        date is { } d && d.Date != IstDateTime.Today ? AttendanceDayCodes.DayKey(d) : null;

    /// <summary>Null when the form can be submitted.</summary>
    public string? Validate()
    {
        if (!IsSettleOnly && (Amount <= 0 || Amount > AmountDue + AmountTolerance))
            return $"Payment must be more than 0 and at most the due amount (₹{AmountDue:N2}).";
        // Without an account the server can only fall back to a cash drawer; for any other mode it would
        // mark the salary paid without posting the money.
        if (!IsSettleOnly && SelectedAccount == null && PayMode?.Value is { } mode && mode != CashEnums.AccountCash)
            return "Choose the Cash & Bank account this payment is made from.";
        if (PayDate is { } d && d.Date > IstDateTime.Today) return "Payment date cannot be in the future.";
        return null;
    }

    [RelayCommand]
    private Task SubmitAsync() => RunExclusiveAsync(async () =>
    {
        if (Validate() is { } problem) { SetError(problem); return; }

        var question = IsSettleOnly
            ? $"Settle {StaffName}'s salary for {PeriodLabel}? No money is paid."
            : $"Pay ₹{Amount:N2} to {StaffName} by {PayMode?.Label}" +
              (SelectedAccount == null ? "?" : $" from {SelectedAccount.Name}?");
        if (!Confirm(question, "Pay Salary")) return;

        SetBusy(true, "Recording payment…");
        try
        {
            var result = await _staffService.PaySalaryAsync(_row.SalaryId!, BuildRequest());
            if (result.Success) { SetBusy(false); Completed?.Invoke(); }
            else SetError(result.Message.Length > 0 ? result.Message : "Payment failed.");
        }
        catch (Exception ex) { SetError(ex.Message); }
    });
}
