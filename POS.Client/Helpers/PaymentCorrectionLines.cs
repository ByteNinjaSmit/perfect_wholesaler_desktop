using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>
/// One entry of an account picker. <c>Balance</c> is null when the user may not see it (or it was not sent);
/// an account that is not <c>Selectable</c> only stays on the line that already holds it.
/// </summary>
public sealed record AccountChoice(
    string Id, string Name, string Type, string DisplayName, decimal? Balance, bool Selectable = true)
{
    public const string CashGroup = "Cash";
    public const string OnlineGroup = "UPI / Bank";

    public bool IsCash => IsCashType(Type);
    public string GroupName => IsCash ? CashGroup : OnlineGroup;
    public string Label => $"{DisplayName} ({(Balance is { } balance ? $"₹{balance:N2}" : Unknown)})";
    public const string Unknown = "—";
    public override string ToString() => Label;

    public static bool IsCashType(string? type) =>
        string.Equals(type, Constants.CashEnums.AccountCash, StringComparison.OrdinalIgnoreCase);

    public static AccountChoice From(Account a) =>
        new(a.Id, a.Name, a.Type, a.DisplayName, a.BalanceHidden ? null : a.CurrentBalance, a.Selectable);
}

/// <summary>What one account gains or loses when the change is saved.</summary>
public sealed record AccountImpact(string Name, decimal Change, decimal? BalanceAfter)
{
    public string ChangeText => Change.ToString("+#,##0.00;-#,##0.00", CultureInfo.CurrentCulture);
    public string BalanceText => $"(balance after {(BalanceAfter is { } after ? $"{after:N2}" : AccountChoice.Unknown)})";
    public bool GoesNegative => BalanceAfter < 0m;
}

/// <summary>One "account + amount" line of a group. All maths is in <see cref="PaymentCorrectionEditor"/>.</summary>
public sealed partial class CorrectionLine : ObservableObject
{
    private readonly PaymentCorrectionEditor _editor;
    private readonly bool _wasCash;
    private AccountChoice? _account;
    private string _amountText;

    internal CorrectionLine(
        PaymentCorrectionEditor editor, CorrectionGroupEdit group, AccountChoice? account, bool wasCash, decimal amount)
    {
        _editor = editor;
        _account = account;
        _wasCash = wasCash;
        Group = group;
        Choices = editor.AccountChoices.Where(c => c.Selectable || c.Id == account?.Id).ToList();
        Amount = amount;
        _amountText = MoneyText.Format(amount);
    }

    public CorrectionGroupEdit Group { get; }
    /// <summary>What this line's picker offers.</summary>
    public IReadOnlyList<AccountChoice> Choices { get; }
    /// <summary>Its account may keep what it holds, but takes no new or changed amount.</summary>
    public bool IsClosed => _account is { Selectable: false };
    public decimal Amount { get; private set; }
    public bool IsInvalid { get; private set; }
    public bool IsCash => _account?.IsCash ?? _wasCash;
    public bool NeedsAccount => _account == null && Amount > 0m;

    public AccountChoice? Account
    {
        get => _account;
        set
        {
            // A combo box pushes null while its list is being rebuilt: that is not a choice.
            if (value == null || value == _account) return;
            _account = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsClosed));
            _editor.AccountChanged();
        }
    }

    /// <summary>The text of the amount box; what the user types is kept exactly as typed.</summary>
    public string AmountText
    {
        get => _amountText;
        set
        {
            if (value != _amountText) _editor.TypeAmount(this, value ?? string.Empty);
        }
    }

    [RelayCommand]
    private void Remove() => _editor.Remove(this);

    internal void Typed(string text)
    {
        IsInvalid = !MoneyText.TryRead(text, out var amount);
        Amount = amount;
        _amountText = text;
        Notify();
    }

    internal void SetAmount(decimal amount)
    {
        if (amount == Amount && !IsInvalid) return;
        Amount = amount;
        IsInvalid = false;
        _amountText = MoneyText.Format(amount);
        Notify();
    }

    private void Notify()
    {
        OnPropertyChanged(nameof(Amount));
        OnPropertyChanged(nameof(AmountText));
        OnPropertyChanged(nameof(NeedsAccount));
    }
}

/// <summary>One card of the change window: the money of the bill itself, or of one later receipt.</summary>
public sealed partial class CorrectionGroupEdit : ObservableObject
{
    private readonly PaymentCorrectionEditor _editor;

    internal CorrectionGroupEdit(PaymentCorrectionEditor editor, CorrectionGroup source)
    {
        _editor = editor;
        Source = source;
    }

    internal CorrectionGroup Source { get; }
    public string Key => Source.Key;
    public string Label => Source.Label;
    public decimal OriginalAmount => Source.Amount;
    public decimal Total => Lines.Sum(l => l.Amount);
    public ObservableCollection<CorrectionLine> Lines { get; } = new();

    public string Subtitle
    {
        get
        {
            var date = Source.Date?.ToString("dd-MMM-yyyy", CultureInfo.CurrentCulture);
            var by = UserText.Of(Source.ReceivedBy);
            return string.Join(" · ", new[] { date, by == UserText.Unknown ? null : $"by {by}" }
                .Where(part => !string.IsNullOrEmpty(part)));
        }
    }

    public bool CanSplit => _editor.CanSplit(this);
    public bool CanAllCash => _editor.CanMoveAll(this, cash: true);
    public bool CanAllOnline => _editor.CanMoveAll(this, cash: false);
    public string SplitLabel => Lines.Count == 0 ? "+ Add payment" : "+ Split";

    [RelayCommand]
    private void Split() => _editor.Split(this);

    [RelayCommand]
    private void AllCash() => _editor.MoveAll(this, cash: true);

    [RelayCommand]
    private void AllOnline() => _editor.MoveAll(this, cash: false);

    internal void Refresh()
    {
        OnPropertyChanged(nameof(Total));
        OnPropertyChanged(nameof(CanSplit));
        OnPropertyChanged(nameof(CanAllCash));
        OnPropertyChanged(nameof(CanAllOnline));
        OnPropertyChanged(nameof(SplitLabel));
    }
}
