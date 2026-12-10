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

namespace POS.Client.ViewModels;

/// <summary>A salary left out of the batch, and why.</summary>
public sealed record PayrollSkip(string Name, string Period, string Reason);

/// <summary>What happened to one salary of the batch.</summary>
public sealed record PayrollOutcome(string Name, string Period, decimal Amount, bool Succeeded, string Message)
{
    public string AmountText => ExportFormatting.FormatInr(Amount);
}

/// <summary>The salaries of one store and the Cash &amp; Bank account they are paid from.</summary>
public partial class PayrollAccountGroup : ObservableObject
{
    public string? StoreId { get; init; }
    public string StoreName { get; init; } = string.Empty;
    public int Count { get; init; }
    public decimal Total { get; init; }
    public string Heading => $"{StoreName}  ·  {Count} salary(ies)  ·  {ExportFormatting.FormatInr(Total)}";
    public ObservableCollection<Account> Accounts { get; } = new();
    [ObservableProperty] private Account? _selectedAccount;
    [ObservableProperty] private string _hint = string.Empty;
}

/// <summary>
/// Confirms and pays a batch of generated salaries, one real salary payment each (there is no bulk
/// pay on the server): every success posts to Cash &amp; Bank, every failure is listed with its reason.
/// </summary>
public partial class RunPayrollViewModel : BaseViewModel
{
    private readonly IStaffService _staffService;
    private readonly ICashBankService _cashBank;
    private readonly List<SalaryBoardRow> _payable;
    private List<Account> _allAccounts = new();

    public string Title { get; }
    public string Scope { get; }
    public IReadOnlyList<PayrollSkip> Skipped { get; }
    public ObservableCollection<PayrollAccountGroup> Groups { get; } = new();
    public ObservableCollection<PayrollOutcome> Outcomes { get; } = new();
    public IReadOnlyList<StaffEnums.Option> PayModeOptions => StaffEnums.PayModeOptions;

    public int PendingCount => _payable.Select(r => r.Staff.Id).Distinct().Count();
    public int SalaryCount => _payable.Count;
    public int SkippedCount => Skipped.Count;
    public bool HasSkipped => Skipped.Count > 0;
    public decimal BatchTotal => _payable.Sum(r => r.AmountDue);
    public string BatchTotalText => ExportFormatting.FormatInr(BatchTotal);

    [ObservableProperty] private StaffEnums.Option? _payMode;
    [ObservableProperty] private DateTime? _payDate = IstDateTime.Today;
    [ObservableProperty] private string _balanceWarning = string.Empty;
    [ObservableProperty] private string _progressText = string.Empty;
    [ObservableProperty] private string _summaryText = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RunCommand))]
    [NotifyPropertyChangedFor(nameof(ShowForm))]
    private bool _isDone;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RunCommand))]
    private bool _isRunning;

    public bool ShowForm => !IsDone;
    /// <summary>At least one payment request left this screen: the board must be reloaded.</summary>
    public bool Attempted { get; private set; }

    /// <summary>Yes / no question (message, title); replaceable for tests.</summary>
    public Func<string, string, bool> Confirm { get; set; } = DialogService.Confirm;

    public RunPayrollViewModel(IStaffService staffService, ICashBankService cashBank,
        IReadOnlyList<SalaryBoardRow> rows, string title, string scope)
    {
        _staffService = staffService;
        _cashBank = cashBank;
        Title = title;
        Scope = scope;
        _payable = rows.Where(r => r.IsSelectable)
            .OrderBy(r => r.DueDate, StringComparer.Ordinal).ThenBy(r => r.Staff.Name)
            .ToList();
        Skipped = rows.Where(r => !r.IsSelectable)
            .Select(r => new PayrollSkip(r.Staff.Name, r.PeriodLabel, SkipReason(r)))
            .ToList();
        _payMode = StaffEnums.PayModeOptions.FirstOrDefault();
        RebuildGroups();
    }

    public static string SkipReason(SalaryBoardRow row) => row.State switch
    {
        StaffEnums.StatePaid => "Already paid",
        StaffEnums.StateNotGenerated => "Salary not generated yet",
        _ when row.Locked => "Locked",
        _ when row.State == StaffEnums.StateNothingDue || row.AmountDue <= 0 =>
            "Nothing to pay (settle it with Pay on the row)",
        _ => "Cannot be paid with your rights",
    };

    [RelayCommand]
    public async Task InitAsync()
    {
        try { _allAccounts = await _cashBank.GetAccountsAsync(); }
        catch { _allAccounts = new List<Account>(); }
        RebuildGroups();
    }

    partial void OnPayModeChanged(StaffEnums.Option? value) => RebuildGroups();

    private string Mode => PayMode?.Value ?? CashEnums.AccountCash;

    private static string GroupKey(SalaryBoardRow row) => row.Staff.StoreId ?? string.Empty;

    private void RebuildGroups()
    {
        foreach (var group in Groups) group.PropertyChanged -= OnGroupChanged;
        Groups.Clear();
        foreach (var rows in _payable.GroupBy(GroupKey))
        {
            var storeId = rows.First().Staff.StoreId;
            var accounts = PaySalaryViewModel.AccountsFor(_allAccounts, Mode, storeId);
            var group = new PayrollAccountGroup
            {
                StoreId = storeId,
                StoreName = string.IsNullOrWhiteSpace(rows.First().Staff.StoreName) ? "Central" : rows.First().Staff.StoreName!,
                Count = rows.Count(),
                Total = rows.Sum(r => r.AmountDue),
            };
            foreach (var account in accounts) group.Accounts.Add(account);
            group.SelectedAccount = DepositAccountSelector.Pick(accounts, null, storeId);
            if (accounts.Count == 0)
                group.Hint = Mode == CashEnums.AccountCash
                    ? "No cash account listed: the store's cash drawer is used."
                    : "No matching Cash & Bank account: these salaries cannot be paid this way.";
            group.PropertyChanged += OnGroupChanged;
            Groups.Add(group);
        }
        CheckBalances();
    }

    private void OnGroupChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PayrollAccountGroup.SelectedAccount)) CheckBalances();
    }

    // A hint only: the server checks the balance on every payment.
    private void CheckBalances()
    {
        BalanceWarning = string.Join(Environment.NewLine, Groups
            .Where(g => g.SelectedAccount != null)
            .GroupBy(g => g.SelectedAccount!.Id)
            .Select(g => (Account: g.First().SelectedAccount!, Needed: g.Sum(x => x.Total)))
            .Where(x => x.Needed > x.Account.CurrentBalance)
            .Select(x => $"{x.Account.Name} holds {ExportFormatting.FormatInr(x.Account.CurrentBalance)} but this batch needs "
                         + $"{ExportFormatting.FormatInr(x.Needed)}. Payments beyond the balance will fail."));
    }

    private bool CanRun() => !IsDone && !IsRunning && _payable.Count > 0;

    [RelayCommand(CanExecute = nameof(CanRun))]
    private Task RunAsync() => RunExclusiveAsync(async () =>
    {
        // ExecuteAsync bypasses CanExecute: a finished batch must never be paid again.
        if (!CanRun()) return;
        if (PayDate is { } d && d.Date > IstDateTime.Today) { SetError("Payment date cannot be in the future."); return; }
        if (!Confirm($"Pay {SalaryCount} salary(ies), {BatchTotalText}, by {PayMode?.Label}?", Title)) return;

        IsRunning = true;
        Attempted = true;
        try
        {
            var accounts = Groups.ToDictionary(g => g.StoreId ?? string.Empty, g => g.SelectedAccount);
            var mode = Mode;
            // Today is stamped by the server; only a back-dated payment sends its date.
            var paidAt = PayDate is { } day && day.Date != IstDateTime.Today ? AttendanceDayCodes.DayKey(day) : null;
            for (var i = 0; i < _payable.Count; i++)
            {
                var row = _payable[i];
                ProgressText = $"Paying {i + 1} of {_payable.Count}: {row.Staff.Name}";
                Outcomes.Add(await PayOneAsync(row, mode, accounts.GetValueOrDefault(GroupKey(row)), paidAt));
            }
        }
        finally
        {
            ProgressText = string.Empty;
            IsRunning = false;
            IsDone = true;
            SummaryText = Summarise();
        }
    });

    private async Task<PayrollOutcome> PayOneAsync(SalaryBoardRow row, string mode, Account? account, string? paidAt)
    {
        PayrollOutcome Outcome(bool ok, string message) =>
            new(row.Staff.Name, row.PeriodLabel, row.AmountDue, ok, message);

        // Never mark a salary paid without a money posting.
        if (account == null && mode != CashEnums.AccountCash)
            return Outcome(false, "No matching Cash & Bank account.");
        try
        {
            var result = await _staffService.PaySalaryAsync(row.SalaryId!, new PaySalaryRequest
            {
                PaymentMode = mode,
                // The exact due: a salary paid meanwhile elsewhere is rejected instead of paid twice.
                Amount = row.AmountDue,
                AccountId = account?.Id,
                PaidAt = paidAt,
            });
            return result.Success
                ? Outcome(true, account == null ? "Paid" : $"Paid from {account.Name}")
                : Outcome(false, result.Message.Length > 0 ? result.Message : "Payment failed.");
        }
        catch (Exception ex) { return Outcome(false, ex.Message); }
    }

    private string Summarise()
    {
        var paid = Outcomes.Where(o => o.Succeeded).ToList();
        var failed = Outcomes.Count - paid.Count;
        var text = $"Paid {paid.Count} of {_payable.Count} salary(ies): {ExportFormatting.FormatInr(paid.Sum(o => o.Amount))}.";
        return failed > 0 ? $"{text} {failed} failed." : text;
    }
}
