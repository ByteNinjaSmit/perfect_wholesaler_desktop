using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;

namespace POS.Client.ViewModels;

/// <summary>
/// Opening credit of a franchise on the store form: the same value as the Branch Accounts old balance
/// (dues from before this software), loaded and saved through the same calls. It is only ever saved while the
/// fields are enabled, so a value that was not loaded can never be overwritten.
/// </summary>
public partial class StoreSettingsViewModel
{
    public const string OpeningCreditHint = "Amount this franchise already owed you before this software.";
    public const string CreditNotSavedPrefix = "Store saved, but the opening credit was not: ";
    public const string CreditLoadingText = "Loading the opening credit…";
    public const string CreditLoadFailedText = "Could not load the opening credit; it will not be changed.";
    public const string CreditNoStoreIdText = "the server did not return the new store.";
    private const string CreditAmountFormat = "0.00";

    [ObservableProperty] private string _openingCreditText = string.Empty;
    [ObservableProperty] private DateTime? _openingCreditDate = IstDateTime.Today;
    [ObservableProperty] private bool _isOpeningCreditEnabled = true;

    /// <summary>"Already received: ₹ x"; empty while nothing was received.</summary>
    [ObservableProperty] private string _openingCreditReceivedText = string.Empty;

    /// <summary>Why the fields are disabled (loading, load failed, advance); empty otherwise.</summary>
    [ObservableProperty] private string _openingCreditNotice = string.Empty;

    // What is stored for the store on the form (0 for a new one).
    private decimal _storedCredit;
    private DateTime? _storedCreditDate;
    private string _storedCreditNote = string.Empty;
    private bool _creditLoadPending;
    // Bumped whenever the form moves to another store, so a slow call never writes into the wrong form.
    private int _formVersion;

    /// <summary>Head office only, on franchise stores.</summary>
    public bool ShowOpeningCredit =>
        IsFranchise && _permissions.IsCentralUser && _permissions.CanUpdate(AppModules.FranchiseSales);

    partial void OnIsFranchiseChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowOpeningCredit));
        if (value) _ = LoadOpeningCreditAsync();
    }

    private void ResetOpeningCredit()
    {
        _formVersion++;
        _creditLoadPending = false;
        _storedCredit = 0m;
        _storedCreditDate = IstDateTime.Today;
        _storedCreditNote = string.Empty;
        OpeningCreditText = string.Empty;
        OpeningCreditDate = IstDateTime.Today;
        OpeningCreditReceivedText = string.Empty;
        OpeningCreditNotice = string.Empty;
        IsOpeningCreditEnabled = true;
    }

    /// <summary>A store was opened for editing: nothing may be saved until its stored value has been read.</summary>
    private void BeginEditOpeningCredit()
    {
        IsOpeningCreditEnabled = false;
        _creditLoadPending = true;
        _ = LoadOpeningCreditAsync();
    }

    private async Task LoadOpeningCreditAsync()
    {
        if (!_creditLoadPending || !ShowOpeningCredit) return;
        _creditLoadPending = false;
        var version = _formVersion;
        OpeningCreditNotice = CreditLoadingText;
        try
        {
            var current = await _franchise.GetOpeningBalanceAsync(EditingId);
            if (version == _formVersion) ApplyOpeningCredit(current);
        }
        catch (Exception)
        {
            if (version != _formVersion) return;
            _creditLoadPending = true; // ticking Franchise again, or re-opening the store, retries
            OpeningCreditNotice = CreditLoadFailedText;
        }
    }

    private void ApplyOpeningCredit(FranchiseOpeningBalance current)
    {
        _storedCredit = current.Amount;
        _storedCreditDate = current.AsOfDate ?? IstDateTime.Today;
        _storedCreditNote = current.Note ?? string.Empty;
        OpeningCreditDate = _storedCreditDate;
        OpeningCreditReceivedText = current.ReceivedText;

        var isAdvance = current.Amount < 0m;
        OpeningCreditText = current.Amount > 0m ? current.Amount.ToString(CreditAmountFormat, CultureInfo.InvariantCulture) : string.Empty;
        OpeningCreditNotice = isAdvance ? $"Advance ₹ {-current.Amount:N2}: change it in Branch Accounts" : string.Empty;
        IsOpeningCreditEnabled = !isAdvance;
    }

    /// <summary>
    /// Validates the fields before the store is saved. <paramref name="toSave"/> is null when there is nothing to
    /// write: hidden or disabled fields, a new store without an amount, or an unchanged value.
    /// </summary>
    private bool TryBuildOpeningCredit(out FranchiseOpeningBalance? toSave, out string error)
    {
        toSave = null;
        error = string.Empty;
        if (!ShowOpeningCredit || !IsOpeningCreditEnabled) return true;

        var amount = string.IsNullOrWhiteSpace(OpeningCreditText) ? "0" : OpeningCreditText;
        if (!FranchiseOpeningBalance.TryCreate(amount, isAdvance: false, OpeningCreditDate, _storedCreditNote,
                IstDateTime.Today, out var balance, out error))
            return false;

        var write = IsEditing
            ? balance.Amount != _storedCredit || balance.AsOfDate != _storedCreditDate?.Date
            : balance.Amount > 0m;
        if (write) toSave = balance;
        return true;
    }

    /// <summary>Null when saved, otherwise the reason it was not.</summary>
    private async Task<string?> SaveOpeningCreditAsync(string storeId, FranchiseOpeningBalance balance)
    {
        if (string.IsNullOrEmpty(storeId)) return CreditNoStoreIdText;
        try
        {
            await _franchise.SaveOpeningBalanceAsync(storeId, balance);
            return null;
        }
        catch (Exception ex) { return ex.Message; }
    }
}
