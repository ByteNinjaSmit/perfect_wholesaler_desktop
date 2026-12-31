using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Staffing;

namespace POS.Client.ViewModels;

public enum SalaryPreviewMode { View, Generate, Regenerate }

/// <summary>
/// One staff member's salary for one cycle: read-only breakdown, or the form that generates /
/// regenerates it with a live preview.
/// </summary>
public partial class SalaryPreviewViewModel : BaseViewModel
{
    private const int PreviewDebounceMs = 300;

    private readonly IStaffService _staffService;
    private readonly string _staffId;
    private readonly string? _periodStart;
    private readonly string? _salaryId;
    private CancellationTokenSource? _previewCts;
    private bool _ready;

    public SalaryPreviewMode Mode { get; }
    public bool IsEditable => Mode != SalaryPreviewMode.View;
    public string Title { get; }

    [ObservableProperty] private decimal _bonus;
    [ObservableProperty] private decimal _penalty;
    [ObservableProperty] private decimal _deductionOther;
    [ObservableProperty] private string _notes = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPreview), nameof(SubmitLabel))]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    private SalaryPreview? _preview;
    [ObservableProperty] private bool _isPreviewLoading;
    [ObservableProperty] private string _previewError = string.Empty;
    /// <summary>The saved figures of an already generated salary (empty otherwise).</summary>
    [ObservableProperty] private string _savedNotice = string.Empty;

    public bool HasPreview => Preview != null;
    public AdvanceCutViewModel AdvanceCut { get; } = new();

    public string SubmitLabel
    {
        get
        {
            var verb = Mode == SalaryPreviewMode.Regenerate ? "Regenerate" : "Generate";
            return Preview == null ? verb : $"{verb} ₹{Preview.NetPayable:N2}";
        }
    }

    /// <summary>Raised after a successful generate / regenerate; the window closes with OK.</summary>
    public event Action? Completed;

    public SalaryPreviewViewModel(IStaffService staffService, SalaryPreviewMode mode, string staffId, string staffTitle,
        string? periodStart, string? salaryId)
    {
        _staffService = staffService;
        Mode = mode;
        _staffId = staffId;
        _periodStart = periodStart;
        _salaryId = string.IsNullOrEmpty(salaryId) ? null : salaryId;
        Title = mode switch
        {
            SalaryPreviewMode.Generate => $"Generate salary — {staffTitle}",
            SalaryPreviewMode.Regenerate => $"Regenerate salary — {staffTitle}",
            _ => $"Salary preview — {staffTitle}",
        };
        AdvanceCut.Edited += Recalculate;
    }

    [RelayCommand]
    public async Task InitAsync()
    {
        if (_salaryId != null && !await LoadSavedAsync()) return;
        _ready = true;
        await LoadPreviewAsync(debounce: false);
    }

    // A generated salary is recalculated with the bonus / deductions it was saved with.
    private async Task<bool> LoadSavedAsync()
    {
        try
        {
            var saved = await _staffService.GetSalaryByIdAsync(_salaryId!);
            if (saved == null) { PreviewError = "Salary record not found."; return false; }
            Bonus = saved.Bonus;
            Penalty = saved.DeductionPenalty;
            DeductionOther = saved.DeductionOther;
            Notes = saved.Notes ?? string.Empty;
            AdvanceCut.Keep(saved.DeductionAdvance);
            SavedNotice = $"Saved salary: net ₹{saved.NetPayable:N2} · paid ₹{saved.AmountPaid:N2} · {saved.StatusLabel}. " +
                          "The breakdown below is recalculated from the current attendance and advances.";
            return true;
        }
        catch (Exception ex) { PreviewError = ex.Message; return false; }
    }

    partial void OnBonusChanged(decimal value) => Recalculate();
    partial void OnPenaltyChanged(decimal value) => Recalculate();
    partial void OnDeductionOtherChanged(decimal value) => Recalculate();

    private void Recalculate()
    {
        if (_ready) _ = LoadPreviewAsync(debounce: true);
    }

    public GenerateSalaryRequest BuildPreviewRequest() => new()
    {
        StaffId = _staffId,
        // An existing salary is addressed by id: its period is no longer a "next cycle" start.
        PeriodStart = _salaryId == null ? _periodStart : null,
        SalaryId = _salaryId,
        Bonus = Bonus,
        Penalty = Penalty,
        DeductionOther = DeductionOther,
        AdvanceToCut = AdvanceCut.Requested,
    };

    private bool HasNegativeAmount => Bonus < 0 || Penalty < 0 || DeductionOther < 0 || AdvanceCut.Amount < 0;

    /// <summary>Latest request wins; typing is debounced.</summary>
    private async Task LoadPreviewAsync(bool debounce)
    {
        _previewCts?.Cancel();
        var cts = new CancellationTokenSource();
        _previewCts = cts;
        Preview = null;
        PreviewError = string.Empty;
        if (HasNegativeAmount)
        {
            PreviewError = "Bonus, penalty, deduction and advance cut cannot be negative.";
            IsPreviewLoading = false;
            return;
        }

        try
        {
            if (debounce) await Task.Delay(PreviewDebounceMs, cts.Token);
            IsPreviewLoading = true;
            var result = await _staffService.PreviewSalaryAsync(BuildPreviewRequest());
            if (cts.IsCancellationRequested) return;
            if (result.Success && result.Data != null)
            {
                AdvanceCut.Load(result.Data);
                Preview = result.Data;
            }
            else PreviewError = result.Message.Length > 0 ? result.Message : "Could not load the salary preview.";
        }
        catch (TaskCanceledException) { /* superseded by a newer input */ }
        catch (Exception ex) { if (!cts.IsCancellationRequested) PreviewError = ex.Message; }
        finally { if (!cts.IsCancellationRequested) IsPreviewLoading = false; }
    }

    private bool CanSubmit() =>
        IsEditable && Preview != null && AdvanceCut.Error.Length == 0
        && (Mode == SalaryPreviewMode.Regenerate || Preview.AlreadyGenerated == null);

    [RelayCommand(CanExecute = nameof(CanSubmit))]
    private Task SubmitAsync() => RunExclusiveAsync(async () =>
    {
        if (!CanSubmit()) return;
        SetBusy(true, "Saving…");
        try
        {
            var result = Mode == SalaryPreviewMode.Regenerate
                ? await _staffService.RegenerateSalaryAsync(_salaryId!, new RegenerateSalaryRequest
                {
                    Bonus = Bonus,
                    Penalty = Penalty,
                    DeductionOther = DeductionOther,
                    AdvanceToCut = AdvanceCut.Requested,
                    Notes = Notes.Trim(),
                })
                : await _staffService.GenerateSalaryAsync(new GenerateSalaryRequest
                {
                    StaffId = _staffId,
                    PeriodStart = _periodStart,
                    Bonus = Bonus,
                    Penalty = Penalty,
                    DeductionOther = DeductionOther,
                    AdvanceToCut = AdvanceCut.Requested,
                    Notes = string.IsNullOrWhiteSpace(Notes) ? null : Notes.Trim(),
                });

            if (result.Success) { SetBusy(false); Completed?.Invoke(); }
            else SetError(result.Message.Length > 0 ? result.Message : "Could not save the salary.");
        }
        catch (Exception ex) { SetError(ex.Message); }
    });
}
