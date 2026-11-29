using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Services.Calculator;

namespace POS.Client.ViewModels;

/// <summary>
/// Smart Calculator: tab 1 is a keypad calculator (<see cref="CalculatorEngine"/>), tab 2 a GST
/// split and a margin / markup helper that recompute live as the inputs change. Pure
/// computation - no API calls; all arithmetic lives in <see cref="CalculatorMath"/>.
/// </summary>
public partial class CalculatorViewModel : BaseViewModel
{
    private const int GeneralTabIndex = 0;
    private static readonly CultureInfo ResultCulture = CultureInfo.GetCultureInfo(CalculatorConstants.DisplayCultureName);

    private readonly CalculatorEngine _engine = new();

    /// <summary>Raised when the window should close (Esc on an already-clear keypad / on the helper tab).</summary>
    public event Action? CloseRequested;

    public CalculatorViewModel()
    {
        _gstRateText = CalculatorMath.FormatPlain(CalculatorConstants.DefaultGstRate);
        RefreshDisplay();
        RecomputeGst();
        RecomputeMargin();
    }

    // ── Tabs ────────────────────────────────────────────────────────────────────

    [ObservableProperty] private int _selectedTabIndex = GeneralTabIndex;

    /// <summary>True while the keypad tab is shown, so typed keys drive the calculator.</summary>
    public bool IsGeneralTabSelected => SelectedTabIndex == GeneralTabIndex;

    partial void OnSelectedTabIndexChanged(int value) => OnPropertyChanged(nameof(IsGeneralTabSelected));

    // ── Tab 1: general calculator ───────────────────────────────────────────────

    [ObservableProperty] private string _display = CalculatorConstants.Zero;
    [ObservableProperty] private string _expression = string.Empty;
    [ObservableProperty] private bool _isDisplayError;

    /// <summary>Digit, '.', operator glyph, '%' or '=' pressed on the keypad.</summary>
    [RelayCommand]
    private void Press(string? key)
    {
        if (string.IsNullOrEmpty(key)) return;
        PressText(key);
    }

    /// <summary>Feeds typed text (keyboard) to the keypad; returns true when any character was used.</summary>
    public bool PressText(string text)
    {
        var used = false;
        foreach (var c in text) used |= _engine.PressChar(c);
        if (used) RefreshDisplay();
        return used;
    }

    [RelayCommand] private void Clear() => Apply(_engine.Clear);
    [RelayCommand] private void ClearEntry() => Apply(_engine.ClearEntry);
    [RelayCommand] private void Backspace() => Apply(_engine.Backspace);
    [RelayCommand] private void ToggleSign() => Apply(_engine.ToggleSign);
    [RelayCommand] private void Evaluate() => Apply(_engine.Evaluate);

    /// <summary>Esc: clears the keypad, or closes the window when there is nothing left to clear.</summary>
    public void HandleEscape()
    {
        if (IsGeneralTabSelected && !_engine.IsCleared)
        {
            Clear();
            return;
        }

        CloseRequested?.Invoke();
    }

    private void Apply(Action action)
    {
        action();
        RefreshDisplay();
    }

    private void RefreshDisplay()
    {
        Display = _engine.Display;
        Expression = _engine.Expression;
        IsDisplayError = _engine.IsError;
    }

    // ── Tab 2: GST split ────────────────────────────────────────────────────────

    public IReadOnlyList<decimal> GstRatePresets => CalculatorConstants.GstRatePresets;

    [ObservableProperty] private string _gstAmountText = string.Empty;
    [ObservableProperty] private string _gstRateText;
    [ObservableProperty] private bool _isGstInclusive;

    [ObservableProperty] private string _taxableText = CalculatorConstants.EmptyResult;
    [ObservableProperty] private string _gstAmountResultText = CalculatorConstants.EmptyResult;
    [ObservableProperty] private string _cgstText = CalculatorConstants.EmptyResult;
    [ObservableProperty] private string _sgstText = CalculatorConstants.EmptyResult;
    [ObservableProperty] private string _igstText = CalculatorConstants.EmptyResult;
    [ObservableProperty] private string _gstTotalText = CalculatorConstants.EmptyResult;
    [ObservableProperty] private string _gstMessage = string.Empty;

    /// <summary>Mirror of <see cref="IsGstInclusive"/> so the "exclusive" radio can bind two-way.</summary>
    public bool IsGstExclusive
    {
        get => !IsGstInclusive;
        set => IsGstInclusive = !value;
    }

    partial void OnGstAmountTextChanged(string value) => RecomputeGst();
    partial void OnGstRateTextChanged(string value) => RecomputeGst();

    partial void OnIsGstInclusiveChanged(bool value)
    {
        OnPropertyChanged(nameof(IsGstExclusive));
        RecomputeGst();
    }

    [RelayCommand]
    private void SetGstRate(decimal rate) => GstRateText = CalculatorMath.FormatPlain(rate);

    private void RecomputeGst()
    {
        GstMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(GstAmountText))
        {
            ShowGst(null);
            return;
        }

        if (!CalculatorMath.TryParseNumber(GstAmountText, out var amount)
            || !CalculatorMath.TryParseNumber(GstRateText, out var rate))
        {
            GstMessage = CalculatorMessages.InvalidNumber;
            ShowGst(null);
            return;
        }

        if (!CalculatorMath.TryComputeGst(amount, rate, IsGstInclusive, out var result, out var error))
        {
            GstMessage = error;
            ShowGst(null);
            return;
        }

        ShowGst(result);
    }

    private void ShowGst(GstBreakdown? b)
    {
        TaxableText = Money(b?.Taxable);
        GstAmountResultText = Money(b?.GstAmount);
        CgstText = Money(b?.Cgst);
        SgstText = Money(b?.Sgst);
        IgstText = Money(b?.Igst);
        GstTotalText = Money(b?.Total);
    }

    // ── Tab 2: margin / markup ──────────────────────────────────────────────────

    [ObservableProperty] private string _costText = string.Empty;
    [ObservableProperty] private string _sellingPriceText = string.Empty;
    [ObservableProperty] private string _marginPercentText = string.Empty;
    [ObservableProperty] private bool _isDriveBySelling = true;

    [ObservableProperty] private string _computedSellingText = CalculatorConstants.EmptyResult;
    [ObservableProperty] private string _profitText = CalculatorConstants.EmptyResult;
    [ObservableProperty] private string _marginResultText = CalculatorConstants.EmptyResult;
    [ObservableProperty] private string _markupResultText = CalculatorConstants.EmptyResult;
    [ObservableProperty] private string _marginMessage = string.Empty;

    /// <summary>Mirror of <see cref="IsDriveBySelling"/> for the "margin %" radio.</summary>
    public bool IsDriveByMargin
    {
        get => !IsDriveBySelling;
        set => IsDriveBySelling = !value;
    }

    partial void OnCostTextChanged(string value) => RecomputeMargin();
    partial void OnSellingPriceTextChanged(string value) => RecomputeMargin();
    partial void OnMarginPercentTextChanged(string value) => RecomputeMargin();

    partial void OnIsDriveBySellingChanged(bool value)
    {
        OnPropertyChanged(nameof(IsDriveByMargin));
        RecomputeMargin();
    }

    private void RecomputeMargin()
    {
        MarginMessage = string.Empty;
        var driver = IsDriveBySelling ? MarginDriver.SellingPrice : MarginDriver.MarginPercent;
        var driverText = driver == MarginDriver.SellingPrice ? SellingPriceText : MarginPercentText;

        if (string.IsNullOrWhiteSpace(CostText) || string.IsNullOrWhiteSpace(driverText))
        {
            ShowMargin(null);
            return;
        }

        if (!CalculatorMath.TryParseNumber(CostText, out var cost)
            || !CalculatorMath.TryParseNumber(driverText, out var driven))
        {
            MarginMessage = CalculatorMessages.InvalidNumber;
            ShowMargin(null);
            return;
        }

        if (cost < 0m)
        {
            MarginMessage = CalculatorMessages.NegativeCost;
            ShowMargin(null);
            return;
        }

        MarginBreakdown result;
        if (driver == MarginDriver.SellingPrice)
        {
            result = CalculatorMath.MarginFromSellingPrice(cost, driven);
        }
        else if (!CalculatorMath.TryMarginFromMarginPercent(cost, driven, out result, out var error))
        {
            MarginMessage = error;
            ShowMargin(null);
            return;
        }

        MarginMessage = result.SellingPrice == 0m ? CalculatorMessages.SellingZero
            : result.Cost == 0m ? CalculatorMessages.CostZero
            : string.Empty;
        ShowMargin(result);
    }

    private void ShowMargin(MarginBreakdown? b)
    {
        ComputedSellingText = Money(b?.SellingPrice);
        ProfitText = Money(b?.Profit);
        MarginResultText = Percent(b?.MarginPercent);
        MarkupResultText = Percent(b?.MarkupPercent);
    }

    // ── Formatting ──────────────────────────────────────────────────────────────

    private static string Money(decimal? value)
        => value is { } v
            ? v.ToString("N" + CalculatorConstants.MoneyDecimals, ResultCulture)
            : CalculatorConstants.EmptyResult;

    private static string Percent(decimal? value)
        => value is { } v
            ? v.ToString("N" + CalculatorConstants.PercentDecimals, ResultCulture) + " %"
            : CalculatorConstants.EmptyResult;
}
