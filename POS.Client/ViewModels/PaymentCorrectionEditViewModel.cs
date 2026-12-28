using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

/// <summary>The change window of one bill: load, edit (through <see cref="PaymentCorrectionEditor"/>), save.</summary>
public partial class PaymentCorrectionEditViewModel : BaseViewModel
{
    private const string Title = PaymentCorrectionConstants.ScreenTitle;

    private readonly IPaymentCorrectionService _service;
    private readonly string _type;
    private readonly string _id;

    public PaymentCorrectionEditViewModel(IPaymentCorrectionService service, string type, string id)
    {
        _service = service;
        _type = type;
        _id = id;
    }

    [ObservableProperty] private PaymentCorrectionEditor? _editor;
    [ObservableProperty] private string _loadError = string.Empty;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CanSave))] [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private bool _isSaving;
    [ObservableProperty] private string _reason = string.Empty;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CanSave))] [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _problem = "Loading…";

    public IReadOnlyList<string> ReasonChips => PaymentCorrectionConstants.ReasonChips;
    public int ReasonMaxLength => PaymentCorrectionConstants.ReasonMaxLength;
    public bool CanSave => !IsSaving && Editor != null && Problem.Length == 0;

    /// <summary>True once the lists behind the window are out of date (saved, or found changed).</summary>
    public bool ListIsStale { get; private set; }

    public bool HasUnsavedChanges => Editor != null && (Editor.HasChanges || Reason.Trim().Length > 0);

    /// <summary>Dialog hooks; replaced by tests.</summary>
    public Func<string, string, bool> Confirm { get; set; } = DialogService.Confirm;
    public Action<string, string> ShowInfo { get; set; } = DialogService.Info;
    public Action<string, string> ShowError { get; set; } = DialogService.Error;

    /// <summary>Raised after a successful save: the window closes.</summary>
    public event EventHandler? Saved;

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsLoading = true;
        LoadError = string.Empty;
        SetEditor(null);
        try { SetEditor(new PaymentCorrectionEditor(await _service.GetBillAsync(_type, _id))); }
        catch (Exception ex) { LoadError = $"Failed to load the bill: {ex.Message}"; }
        finally { IsLoading = false; }
    }

    private void SetEditor(PaymentCorrectionEditor? editor)
    {
        if (Editor != null) Editor.Changed -= OnEdited;
        Editor = editor;
        if (editor != null) editor.Changed += OnEdited;
        Check();
    }

    private void OnEdited(object? sender, EventArgs e) => Check();

    private void Check() => Problem = Editor == null ? "The bill is not loaded." : Editor.Problem() ?? ReasonProblem();

    private string ReasonProblem() =>
        Reason.Trim().Length < PaymentCorrectionConstants.ReasonMinLength
            ? $"Enter the reason (at least {PaymentCorrectionConstants.ReasonMinLength} characters)."
            : string.Empty;

    partial void OnReasonChanged(string value) => Check();

    [RelayCommand]
    private void UseReason(string? chip)
    {
        if (!string.IsNullOrEmpty(chip)) Reason = chip;
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private Task SaveAsync() => RunExclusiveAsync(async () =>
    {
        if (!CanSave || Editor == null) return;
        var request = Editor.BuildRequest(Reason);
        if (!Confirm(ConfirmText(Editor), Title)) return;

        bool saved;
        IsSaving = true;
        try { saved = await SendAsync(request); }
        finally { IsSaving = false; }

        // Raised once saving has ended, so the window may close.
        if (saved) Saved?.Invoke(this, EventArgs.Empty);
    });

    private async Task<bool> SendAsync(SavePaymentCorrectionRequest request)
    {
        try
        {
            await _service.SaveAsync(_type, _id, request);
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
        {
            ListIsStale = true;
            ShowError($"{ex.Message}\n\nThe bill has been reloaded. Check it and make your change again.", Title);
            await LoadAsync();
            return false;
        }
        catch (ApiException ex) when ((int?)ex.StatusCode < 500)
        {
            ShowError(ex.Message, Title);
            return false;
        }
        catch (Exception ex)
        {
            // No clear answer: the change may or may not have been saved. Show what the server holds now.
            ListIsStale = true;
            ShowError($"The server did not confirm the change: {ex.Message}\n\nThe bill has been reloaded. " +
                      "Check it before saving again.", Title);
            await LoadAsync();
            return false;
        }

        ListIsStale = true;
        ShowInfo("The payment was changed.", Title);
        SetEditor(null);
        return true;
    }

    private static string ConfirmText(PaymentCorrectionEditor editor)
    {
        var impacts = editor.Impacts.Count == 0
            ? "No account balance will change."
            : string.Join("\n", editor.Impacts.Select(i => $"{i.Name}  {i.ChangeText}"));
        var credit = editor.CreditEditable ? $"\nCredit after the change: ₹{editor.Credit:N2}" : string.Empty;
        return $"Change the payment of {editor.Bill.TypeLabel} {editor.Bill.RefNo}?\n\n{impacts}{credit}";
    }
}
