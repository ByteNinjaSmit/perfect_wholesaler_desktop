using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;

namespace POS.Client.ViewModels.Reports;

/// <summary>One filter chip of the Credit Statement (direction, status, money in / out).</summary>
public sealed partial class CreditChip : ObservableObject
{
    public string Label { get; }
    public string Value { get; }
    [ObservableProperty] private bool _isActive;

    public CreditChip(string label, string value) { Label = label; Value = value; }
}

/// <summary>One tab with the amounts to receive / pay of its accounts.</summary>
public sealed partial class CreditTab : ObservableObject
{
    public string Kind { get; }
    public string Label { get; }

    [ObservableProperty] private bool _isActive;
    [ObservableProperty] private bool _isVisible = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasReceivable))]
    private decimal _receivable;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPayable))]
    private decimal _payable;

    public bool HasReceivable => Receivable > 0m;
    public bool HasPayable => Payable > 0m;

    public CreditTab(string kind, string label) { Kind = kind; Label = label; }

    public void SetAmounts(decimal receivable, decimal payable)
    {
        Receivable = receivable;
        Payable = payable;
    }
}

/// <summary>Money in / out of one Cash &amp; Bank account on the History tab; a click filters the list to it.</summary>
public sealed record CreditAccountChip(string AccountId, string Name, decimal MoneyIn, decimal MoneyOut, bool IsActive);

/// <summary>Loading / empty / error state of the list (bound by the shared ListStateOverlay).</summary>
public sealed partial class CreditListState : ObservableObject
{
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private string _emptyText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _errorMessage = string.Empty;

    public bool HasError => ErrorMessage.Length > 0;
    public ICommand RetryCommand { get; }

    public CreditListState(ICommand retry) => RetryCommand = retry;

    public void Start()
    {
        ErrorMessage = string.Empty;
        IsEmpty = false;
        IsLoading = true;
    }

    public void Loaded(int rows, string emptyText)
    {
        EmptyText = emptyText;
        IsEmpty = rows == 0;
        IsLoading = false;
    }

    public void Failed(string message)
    {
        ErrorMessage = message;
        IsLoading = false;
    }
}
