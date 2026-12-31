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

namespace POS.Client.ViewModels.Staffing;

/// <summary>
/// Pay Salary in one step for a person's oldest due cycle: shows the calculation, then generates the
/// salary (only when it is not generated yet) and pays it. A salary is never generated twice, and the
/// amount paid is never different from the one that was on screen.
/// </summary>
public partial class StaffPayViewModel : BaseViewModel
{
    private const decimal AmountTolerance = 0.01m;
    private const int PreviewDebounceMs = 300;
    private const string Title = "Pay Salary";

    private readonly IStaffService _staffService;
    private readonly ICashBankService _cashBank;
    private readonly StaffRights _rights;
    private readonly StaffOverviewRow _row;

    private string? _salaryId;
    // A generated salary nothing was paid on, whose advance cut may still be changed (regenerate).
    private StaffSalary? _stored;
    private decimal _due;
    private decimal _shownDue;
    private bool _amountEdited;
    private bool _settingAmount;
    private bool _ready;
    private CancellationTokenSource? _previewCts;

    public string StaffName => _row.Staff.Name;
    public AdvanceCutViewModel AdvanceCut { get; } = new();
    public ObservableCollection<Account> Accounts { get; } = new();

    [ObservableProperty] private bool _nothingDue;
    [ObservableProperty] private string _nothingDueText = string.Empty;
    [ObservableProperty] private string _periodText = string.Empty;
    [ObservableProperty] private string _moreDueText = string.Empty;
    [ObservableProperty] private IReadOnlyList<PayLine> _lines = Array.Empty<PayLine>();
    [ObservableProperty] private string _warningsText = string.Empty;
    [ObservableProperty] private bool _isLoading;

    // Adjustments: only before the salary is generated.
    [ObservableProperty] private bool _canAdjust;
    [ObservableProperty] private decimal _bonus;
    [ObservableProperty] private decimal _penalty;
    [ObservableProperty] private decimal _deductionOther;

    [ObservableProperty] private decimal _amount;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NeedsReference))]
    private Account? _selectedAccount;
    [ObservableProperty] private DateTime? _payDate = IstDateTime.Today;
    [ObservableProperty] private string _transactionId = string.Empty;
    [ObservableProperty] private string _note = string.Empty;
    [ObservableProperty] private string _accountHint = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowMoneyFields), nameof(ConfirmLabel), nameof(NeedsReference))]
    private bool _isSettleOnly;
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    private bool _canSubmit;

    public bool ShowMoneyFields => !IsSettleOnly;
    public string ConfirmLabel => IsSettleOnly ? "Settle ₹0" : "Pay";
    public bool NeedsReference => ShowMoneyFields && PaymentMode != CashEnums.AccountCash;
    public bool CanGiveAdvance => _rights.GiveAdvance && _row.Staff.IsActive;

    private string PaymentMode => SelectedAccount?.Type ?? CashEnums.AccountCash;

    /// <summary>True once anything was written (a generated salary counts).</summary>
    public bool Changed { get; private set; }
    public bool AdvanceRequested { get; private set; }

    /// <summary>Yes / no question (message, title); replaceable for tests.</summary>
    public Func<string, string, bool> Confirm { get; set; } = DialogService.Confirm;

    /// <summary>The window closes.</summary>
    public event Action? Completed;

    public StaffPayViewModel(IStaffService staffService, ICashBankService cashBank,
        IPermissionService permissions, StaffOverviewRow row)
    {
        _staffService = staffService;
        _cashBank = cashBank;
        _rights = new StaffRights(permissions);
        _row = row;
        _salaryId = row.SalaryDue?.Oldest?.SalaryId;
        AdvanceCut.Edited += Recalculate;
    }

    [RelayCommand]
    public async Task InitAsync()
    {
        if (!StaffActionRules.HasSalaryDue(_row) || _row.SalaryDue!.Oldest is not { } oldest)
        {
            ShowNothingDue();
            return;
        }
        var cycles = _row.SalaryDue.Cycles;
        MoreDueText = cycles > 1 ? $"{cycles} cycles are due. This is the oldest one." : string.Empty;
        PeriodText = $"{StaffDates.Long(oldest.PeriodStart)} – {StaffDates.Long(oldest.PeriodEnd)}";

        IsLoading = true;
        await LoadAccountsAsync();
        await LoadCalculationAsync();
        _ready = true;
        IsLoading = false;
    }

    private void ShowNothingDue()
    {
        NothingDue = true;
        NothingDueText = "No salary is due." + (_row.Cycle is { } cycle
            ? $"\nThe running cycle ends on {StaffDates.Long(cycle.PeriodEnd)} and the salary is due on {StaffDates.Long(cycle.DueDate)}."
            : string.Empty);
    }

    private async Task LoadAccountsAsync()
    {
        var storeId = _row.Staff.StoreRef?.Id;
        List<Account> all;
        try { all = await _cashBank.GetAccountsAsync(); }
        catch { all = new List<Account>(); }

        var list = all.Where(a => a.Type is CashEnums.AccountCash or CashEnums.AccountBank or CashEnums.AccountUpi)
            .Where(a => DepositAccountSelector.InScope(a, storeId))
            .ToList();
        Accounts.Clear();
        foreach (var a in list) Accounts.Add(a);
        var cash = list.Where(a => a.Type == CashEnums.AccountCash).ToList();
        SelectedAccount = DepositAccountSelector.Pick(cash.Count > 0 ? cash : list, null, storeId);
        AccountHint = list.Count > 0 ? string.Empty
            : "No Cash & Bank account found. It will be paid in cash from the store drawer.";
    }

    private Task LoadCalculationAsync() =>
        _salaryId == null ? LoadPreviewAsync(CancellationToken.None) : LoadSalaryAsync();

    // ── Already generated: the saved figures ───────────────────────
    private async Task LoadSalaryAsync()
    {
        CanAdjust = false;
        try
        {
            var salary = await _staffService.GetSalaryByIdAsync(_salaryId!);
            if (salary == null) { Block("The salary record was not found. Please refresh."); return; }
            Show(salary);
            await OfferCutChangeAsync(salary);
        }
        catch (Exception ex) { Block(ex.Message); }
    }

    private bool CanChangeCut(StaffSalary salary) =>
        _rights.GenerateSalary && _rights.PaySalary && salary.AmountPaid == 0 && !salary.Locked
        && salary.EffectiveState is StaffEnums.StatePending or StaffEnums.StateNothingDue
        && salary.PerDayRate > 0; // records from before salary cycles are left as they are

    private async Task OfferCutChangeAsync(StaffSalary salary)
    {
        if (!CanChangeCut(salary)) return;
        try
        {
            AdvanceCut.Keep(salary.DeductionAdvance);
            var result = await _staffService.PreviewSalaryAsync(Recompute(salary, salary.DeductionAdvance));
            if (!result.Success || result.Data is not { } preview) return;
            _stored = salary;
            AdvanceCut.Load(preview);
        }
        catch { /* the stored cut stays read-only */ }
    }

    private GenerateSalaryRequest Recompute(StaffSalary stored, decimal cut) => new()
    {
        StaffId = _row.Staff.Id,
        SalaryId = stored.Id,
        Bonus = stored.Bonus,
        Penalty = stored.DeductionPenalty,
        DeductionOther = stored.DeductionOther,
        AdvanceToCut = cut,
    };

    private bool CutChanged => _stored != null && Math.Abs(AdvanceCut.Amount - _stored.DeductionAdvance) > AmountTolerance;

    private void Show(StaffSalary salary)
    {
        _stored = null;
        AdvanceCut.ShowStored(salary.DeductionAdvance);
        ShowFigures(salary);
    }

    private void ShowFigures(StaffSalary salary)
    {
        CanAdjust = false;
        Lines = PayLines.From(salary);
        IsSettleOnly = salary.AmountDue <= 0;
        SetDue(salary.AmountDue);
        _amountEdited = false;
        SetAmount(salary.AmountDue);
        WarningsText = salary.Locked ? "This salary is locked. Unlock it on the Salary tab to pay it." : string.Empty;
        CanSubmit = _rights.PaySalary && salary.IsPayable && !salary.Locked;
    }

    // ── Not generated yet: dry run ─────────────────────────────────
    private GenerateSalaryRequest PreviewRequest() => new()
    {
        StaffId = _row.Staff.Id,
        PeriodStart = _row.SalaryDue!.Oldest!.PeriodStart,
        Bonus = Bonus,
        Penalty = Penalty,
        DeductionOther = DeductionOther,
        AdvanceToCut = AdvanceCut.Requested,
    };

    private async Task LoadPreviewAsync(CancellationToken ct)
    {
        CanSubmit = false;
        if (Bonus < 0 || Penalty < 0 || DeductionOther < 0)
        {
            Block("Bonus, penalty and other deduction cannot be negative.");
            return;
        }
        if (AdvanceCut.Amount < 0)
        {
            AdvanceCut.Validate();
            Block(AdvanceCut.Error);
            return;
        }
        try
        {
            var result = await _staffService.PreviewSalaryAsync(PreviewRequest());
            if (ct.IsCancellationRequested) return;
            if (!result.Success || result.Data is not { } preview)
            {
                Block(result.Message.Length > 0 ? result.Message : "Could not work out the salary.");
                return;
            }
            // Generated in the meantime (another screen or an earlier attempt): continue with payment.
            if (preview.AlreadyGenerated is { SalaryId.Length: > 0 } existing)
            {
                _salaryId = existing.SalaryId;
                await LoadSalaryAsync();
                return;
            }
            CanAdjust = _rights.GenerateSalary;
            AdvanceCut.Load(preview);
            if (!_rights.GenerateSalary) AdvanceCut.ShowStored(preview.Advance.Deducted);
            ShowPreview(preview, preview.Warnings.ToList());
        }
        catch (Exception ex) { if (!ct.IsCancellationRequested) Block(ex.Message); }
    }

    // A generated salary whose cut was changed: what regenerating it would give.
    private async Task LoadChangedCutAsync(StaffSalary stored, CancellationToken ct)
    {
        if (!CutChanged)
        {
            AdvanceCut.Validate();
            ShowFigures(stored);
            return;
        }
        if (AdvanceCut.Amount < 0)
        {
            AdvanceCut.Validate();
            Block(AdvanceCut.Error);
            return;
        }
        try
        {
            var result = await _staffService.PreviewSalaryAsync(Recompute(stored, AdvanceCut.Amount));
            if (ct.IsCancellationRequested) return;
            if (!result.Success || result.Data is not { } preview)
            {
                Block(result.Message.Length > 0 ? result.Message : "Could not work out the salary.");
                return;
            }
            AdvanceCut.Load(preview);
            // The "already generated" notice is expected here.
            ShowPreview(preview, new List<string> { "The salary is worked out again with this advance cut." });
        }
        catch (Exception ex) { if (!ct.IsCancellationRequested) Block(ex.Message); }
    }

    private void ShowPreview(SalaryPreview preview, List<string> warnings)
    {
        Lines = PayLines.From(preview);
        IsSettleOnly = preview.NetPayable <= 0;
        SetDue(preview.NetPayable);
        if (!_amountEdited) SetAmount(Math.Max(0, preview.NetPayable));
        if (!_rights.GenerateSalary) warnings.Add("You don't have permission to generate salary.");
        WarningsText = string.Join(Environment.NewLine, warnings);
        CanSubmit = _rights.PaySalary && _rights.GenerateSalary && AdvanceCut.Error.Length == 0;
    }

    private void Block(string reason)
    {
        WarningsText = reason;
        CanSubmit = false;
    }

    private void SetDue(decimal due)
    {
        _due = Math.Max(0, due);
        _shownDue = _due;
    }

    private void SetAmount(decimal amount)
    {
        _settingAmount = true;
        Amount = amount;
        _settingAmount = false;
    }

    partial void OnAmountChanged(decimal value)
    {
        if (!_settingAmount) _amountEdited = true;
    }

    partial void OnBonusChanged(decimal value) => Recalculate();
    partial void OnPenaltyChanged(decimal value) => Recalculate();
    partial void OnDeductionOtherChanged(decimal value) => Recalculate();

    private void Recalculate()
    {
        if (!_ready || (_salaryId != null && _stored == null)) return;
        _previewCts?.Cancel();
        var cts = _previewCts = new CancellationTokenSource();
        CanSubmit = false; // never pay figures that are being worked out again
        _ = RecalculateAsync(cts.Token);
    }

    private async Task RecalculateAsync(CancellationToken ct)
    {
        try
        {
            await Task.Delay(PreviewDebounceMs, ct);
            await (_stored is { } stored ? LoadChangedCutAsync(stored, ct) : LoadPreviewAsync(ct));
        }
        catch (TaskCanceledException) { /* a newer input took over */ }
    }

    /// <summary>Null when the form can be submitted.</summary>
    public string? Validate()
    {
        if (!IsSettleOnly && (Amount <= 0 || Amount > _due + AmountTolerance))
            return $"Payment must be more than 0 and at most the due amount ({ExportFormatting.FormatInr(_due)}).";
        if (PayDate is { } d && d.Date > IstDateTime.Today) return "Payment date cannot be in the future.";
        return null;
    }

    private PaySalaryRequest PayRequest() => new()
    {
        PaymentMode = PaymentMode,
        Amount = IsSettleOnly ? null : Amount,
        AccountId = IsSettleOnly ? null : SelectedAccount?.Id,
        PaidAt = PaySalaryViewModel.PaidAtOrNull(PayDate),
        TransactionId = NeedsReference && !string.IsNullOrWhiteSpace(TransactionId) ? TransactionId.Trim() : null,
        Note = string.IsNullOrWhiteSpace(Note) ? null : Note.Trim(),
    };

    [RelayCommand(CanExecute = nameof(CanSubmit))]
    private Task SubmitAsync() => RunExclusiveAsync(async () =>
    {
        if (!CanSubmit) return;
        ClearError();
        if (Validate() is { } problem) { SetError(problem); return; }
        var question = IsSettleOnly
            ? $"Settle {StaffName}'s salary for {PeriodText}? No money is paid."
            : $"Pay {ExportFormatting.FormatInr(Amount)} to {StaffName}" +
              (SelectedAccount == null ? " in cash?" : $" from {SelectedAccount.Name}?");
        if (AdvanceCut.IsVisible && !AdvanceCut.IsReadOnly)
            question += $"\nCut from advance: {ExportFormatting.FormatInr(AdvanceCut.Amount)}.";
        if (!Confirm(question, Title)) return;

        SetBusy(true, "Saving…");
        try
        {
            var generatedNow = _salaryId == null;
            if (generatedNow && !await GenerateAsync()) return;
            if (CutChanged && !await RegenerateAsync()) return;
            await PayAsync(generatedNow);
        }
        catch (Exception ex) { SetError(Explain(ex.Message)); }
        finally { SetBusy(false); }
    });

    // What the user must know when a call fails after the salary exists.
    private string Explain(string message) => _salaryId != null && Changed
        ? $"The salary is generated but the payment was not made: {message}\nPress {ConfirmLabel} again to pay it."
        : message;

    private async Task<bool> GenerateAsync()
    {
        ApiResponse<StaffSalary> result;
        try
        {
            result = await _staffService.GenerateSalaryAsync(PreviewRequest());
        }
        catch (Exception ex)
        {
            // The request may have reached the server: look before anyone tries again.
            await LoadPreviewAsync(CancellationToken.None);
            Changed |= _salaryId != null;
            SetError(Explain(ex.Message));
            return false;
        }

        if (result.Success && result.Data != null)
        {
            _salaryId = result.Data.Id;
            Changed = true;
            return true;
        }

        await LoadPreviewAsync(CancellationToken.None); // picks up a salary that already exists
        SetError(result.Message.Length > 0 ? result.Message : "Could not generate the salary.");
        return false;
    }

    // Saves the changed advance cut into the generated salary before it is paid.
    private async Task<bool> RegenerateAsync()
    {
        var stored = _stored!;
        var current = await _staffService.GetSalaryByIdAsync(stored.Id);
        if (current == null || !CanChangeCut(current))
        {
            if (current != null) Show(current);
            SetError("This salary was changed elsewhere and its advance cut cannot be changed now.");
            return false;
        }

        ApiResponse<StaffSalary> result;
        try
        {
            result = await _staffService.RegenerateSalaryAsync(stored.Id, new RegenerateSalaryRequest
            {
                Bonus = stored.Bonus,
                Penalty = stored.DeductionPenalty,
                DeductionOther = stored.DeductionOther,
                AdvanceToCut = AdvanceCut.Amount,
            });
        }
        catch (Exception ex)
        {
            Changed = true;
            await LoadSalaryAsync();
            SetError($"The server did not answer: {ex.Message}\nNothing was paid. Check the figures and try again.");
            return false;
        }
        if (!result.Success || result.Data == null)
        {
            SetError(result.Message.Length > 0 ? result.Message : "Could not change the advance cut.");
            return false;
        }
        Changed = true;
        _stored = null;
        AdvanceCut.ShowStored(result.Data.DeductionAdvance);
        return true;
    }

    private async Task PayAsync(bool generatedNow)
    {
        // Read again just before money moves: paid, locked or changed elsewhere must stop here.
        var shown = _shownDue;
        var typed = Amount;
        var salary = await _staffService.GetSalaryByIdAsync(_salaryId!);
        if (salary == null) { SetError(Explain("The salary record was not found.")); return; }
        // ₹0 with no advance or incentive: generating it was all there was to do.
        if (salary.EffectiveState == StaffEnums.StateNothingDue && !salary.Locked)
        {
            Completed?.Invoke();
            return;
        }
        if (!salary.IsPayable || salary.Locked)
        {
            Show(salary);
            SetError(salary.Locked ? "This salary is locked." : "This salary has nothing left to pay.");
            return;
        }
        if (Math.Abs(salary.AmountDue - shown) > AmountTolerance)
        {
            Show(salary);
            SetError(Explain($"The amount due is now {ExportFormatting.FormatInr(salary.AmountDue)}. Please check it."));
            return;
        }

        SetAmount(typed);
        ApiResponse<StaffSalary> result;
        try
        {
            result = await _staffService.PaySalaryAsync(_salaryId!, PayRequest());
        }
        catch (Exception ex)
        {
            // The payment may have reached the server: show what is left before anything is paid again.
            Changed = true;
            await LoadSalaryAsync();
            SetError($"The server did not answer: {ex.Message}\nCheck what is left to pay before paying again.");
            return;
        }
        if (!result.Success)
        {
            var message = result.Message.Length > 0 ? result.Message : "Payment failed.";
            if (generatedNow) Show(salary);
            SetAmount(typed);
            SetError(Explain(message));
            return;
        }
        Changed = true;
        Completed?.Invoke();
    }

    /// <summary>Nothing is due: give an advance instead.</summary>
    [RelayCommand]
    private void GiveAdvance()
    {
        if (!CanGiveAdvance) return;
        AdvanceRequested = true;
        Completed?.Invoke();
    }
}
