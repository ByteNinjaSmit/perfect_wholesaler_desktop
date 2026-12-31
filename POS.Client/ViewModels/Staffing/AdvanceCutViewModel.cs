using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Models;
using POS.Client.Services.Export;

namespace POS.Client.ViewModels.Staffing;

/// <summary>
/// "Cut from advance": how much of the open advance this salary recovers. Until something is chosen the
/// server decides (all the salary allows) and the box shows that figure.
/// </summary>
public partial class AdvanceCutViewModel : ObservableObject
{
    private const decimal Tolerance = 0.01m;

    private decimal _reserved;
    private decimal _gross;
    private decimal? _kept;
    private bool _setting;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LeftText))]
    private decimal _amount;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Label), nameof(IsVisible), nameof(LeftText))]
    private decimal _openBalance;
    [ObservableProperty] private bool _isReadOnly;
    [ObservableProperty] private string _error = string.Empty;

    /// <summary>The user changed the amount.</summary>
    public event Action? Edited;

    public bool IsTyped { get; private set; }

    public bool IsVisible => OpenBalance > 0 || Amount > 0;

    public string Label => IsReadOnly || OpenBalance <= 0
        ? "Cut from advance (₹)"
        : $"Cut from advance (owes {ExportFormatting.FormatInr(OpenBalance)})";

    /// <summary>The most this salary can recover.</summary>
    public decimal Max => Math.Max(0, Math.Min(OpenBalance - _reserved, _gross));

    public string LeftText
    {
        get
        {
            if (IsReadOnly || OpenBalance <= 0) return string.Empty;
            var text = $"Advance left after this salary: {ExportFormatting.FormatInr(Math.Max(0, OpenBalance - Amount))}";
            return _reserved <= 0 ? text
                : $"{text} ({ExportFormatting.FormatInr(_reserved)} of it is set to be cut from another unpaid salary)";
        }
    }

    /// <summary>The <c>advanceToCut</c> to send; null lets the server cut all the salary allows.</summary>
    public decimal? Requested => IsTyped ? Amount : _kept;

    /// <summary>A generated salary keeps the cut it was saved with unless the user changes it.</summary>
    public void Keep(decimal stored) => _kept = stored;

    /// <summary>Balances from a dry run; an untouched box follows what the server would cut.</summary>
    public void Load(SalaryPreview preview)
    {
        IsReadOnly = false;
        _reserved = preview.Advance.ReservedByUnpaidSalaries;
        _gross = preview.Gross;
        OpenBalance = preview.Advance.OpenBalance;
        if (!IsTyped) Set(preview.Advance.Deducted);
        Refresh();
        Validate();
    }

    /// <summary>The cut of a salary that can no longer be changed.</summary>
    public void ShowStored(decimal stored)
    {
        IsTyped = false;
        IsReadOnly = true;
        Set(stored);
        Error = string.Empty;
        Refresh();
    }

    /// <summary>False (with <see cref="Error"/> set) when the typed amount cannot be cut.</summary>
    public bool Validate()
    {
        Error = !IsTyped ? string.Empty
            : Amount < 0 ? "The amount to cut cannot be negative."
            : Amount > Max + Tolerance ? $"At most {ExportFormatting.FormatInr(Max)} can be cut from this salary."
            : string.Empty;
        return Error.Length == 0;
    }

    private void Set(decimal amount)
    {
        _setting = true;
        Amount = amount;
        _setting = false;
    }

    private void Refresh()
    {
        OnPropertyChanged(nameof(Label));
        OnPropertyChanged(nameof(IsVisible));
        OnPropertyChanged(nameof(LeftText));
    }

    partial void OnAmountChanged(decimal value)
    {
        if (_setting) return;
        IsTyped = true;
        Edited?.Invoke();
    }
}
