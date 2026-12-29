using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Quick filter chips, the collapsed "More filters" panel and the History date chips. A quick filter only sets the
/// detailed filters; its chip reads as active while they still match. Filters survive tab switches and reloads.
/// </summary>
public sealed partial class CreditStatementViewModel
{
    private string _status = CreditStatementConstants.StatusOpen;
    private CreditDateChoice? _dateChoice;

    public IReadOnlyList<CreditChip> QuickChips { get; } =
        CreditStatementFilters.QuickFilters.Select(f => new CreditChip(f.Label, f.Label)).ToList();

    public IReadOnlyList<FilterOption> AgeOptions { get; } =
        CreditStatementFilters.Ages.Select(a => new FilterOption(a.Label, a.Value)).ToList();

    public IReadOnlyList<FilterOption> FlowOptions { get; } = new FilterOption[]
    {
        new("In and out", CreditStatementConstants.FlowAll),
        new("Money in", CreditStatementConstants.FlowIn),
        new("Money out", CreditStatementConstants.FlowOut),
    };

    public IReadOnlyList<FilterOption> MethodOptions { get; } =
        CreditStatementFilters.Methods.Select(m => new FilterOption(m.Label, m.Value)).ToList();

    public IReadOnlyList<CreditChip> DateChips { get; } =
        CreditStatementFilters.DateChoices.Select(c => new CreditChip(c.Label, c.Choice.ToString())).ToList();

    [ObservableProperty] private FilterOption _selectedAge = null!;
    [ObservableProperty] private string _minAmountText = string.Empty;
    [ObservableProperty] private string _maxAmountText = string.Empty;
    [ObservableProperty] private string _idleDaysText = string.Empty;
    [ObservableProperty] private FilterOption _selectedFlow = null!;
    [ObservableProperty] private FilterOption _selectedMethod = null!;
    [ObservableProperty] private bool _isMoreFiltersOpen;

    /// <summary>Detailed filters in force on the open tab (sort is not a filter).</summary>
    public int ActiveFilterCount => IsHistoryTab
        ? Count(!string.IsNullOrEmpty(SelectedHistoryKind?.Value), SelectedFlow.Value != CreditStatementConstants.FlowAll,
            SelectedMethod.Value != CreditStatementFilters.MethodAll, _accountFilter != null)
        : Count(SelectedAge.Value != CreditStatementFilters.AgeAll, !string.IsNullOrWhiteSpace(MinAmountText),
            !string.IsNullOrWhiteSpace(MaxAmountText), !string.IsNullOrWhiteSpace(IdleDaysText));

    public string MoreFiltersText => ActiveFilterCount == 0
        ? CreditStatementFilters.MoreFilters
        : $"{CreditStatementFilters.MoreFilters} ({ActiveFilterCount})";

    private static int Count(params bool[] active) => active.Count(a => a);

    private void InitFilters()
    {
        SelectedAge = AgeOptions[0];
        SelectedSort = SortOptions[0];
        SelectedFlow = FlowOptions[0];
        SelectedMethod = MethodOptions[0];
        KindOptions.Add(AllKinds);
        SelectedHistoryKind = AllKinds;
        ResetAccountOptions();
        PropertyChanged += OnDateRangeChanged;
        UseCurrentMonth();
        MarkChips();
    }

    private void OnDateRangeChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(DateFrom) or nameof(DateTo)) MarkDateChips();
    }

    [RelayCommand]
    private void ToggleMoreFilters() => IsMoreFiltersOpen = !IsMoreFiltersOpen;

    [RelayCommand]
    private Task SelectQuickFilterAsync(CreditChip? chip)
    {
        var filter = CreditStatementFilters.QuickFilters.FirstOrDefault(f => f.Label == chip?.Value);
        if (filter == null) return Task.CompletedTask;
        Silently(() =>
        {
            _status = filter.Status;
            SelectedAge = AgeOptions.First(o => o.Value == filter.Age);
            MinAmountText = filter.MinAmount?.ToString("0.##", CultureInfo.InvariantCulture) ?? string.Empty;
            MaxAmountText = string.Empty;
            IdleDaysText = filter.IdleDays?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        });
        MarkChips();
        return ReloadFromFirstPageAsync();
    }

    partial void OnSelectedAgeChanged(FilterOption value) => OnFilterChanged(value);
    partial void OnMinAmountTextChanged(string value) => OnFilterChanged(value);
    partial void OnMaxAmountTextChanged(string value) => OnFilterChanged(value);
    partial void OnIdleDaysTextChanged(string value) => OnFilterChanged(value);
    partial void OnSelectedFlowChanged(FilterOption value) => OnFilterChanged(value);
    partial void OnSelectedMethodChanged(FilterOption value) => OnFilterChanged(value);
    partial void OnSelectedSortChanged(FilterOption value) => OnFilterChanged(value);
    partial void OnSelectedHistoryKindChanged(FilterOption? value) => OnFilterChanged(value);

    /// <summary>A filter the user changed applies at once. A combo being rebuilt passes null: ignored.</summary>
    private void OnFilterChanged(object? value)
    {
        if (!_ready || value == null) return;
        MarkChips();
        _ = ReloadFromFirstPageAsync();
    }

    private void Silently(Action change)
    {
        var ready = _ready;
        _ready = false;
        change();
        _ready = ready;
    }

    private void MarkChips()
    {
        for (var i = 0; i < QuickChips.Count; i++)
            QuickChips[i].IsActive = Matches(CreditStatementFilters.QuickFilters[i]);
        OnPropertyChanged(nameof(ActiveFilterCount));
        OnPropertyChanged(nameof(MoreFiltersText));
    }

    private bool Matches(CreditQuickFilter filter) =>
        TryReadAmounts(out var min, out var max, out var idle, out _)
        && filter.Status == _status && filter.Age == SelectedAge.Value
        && filter.MinAmount == min && max == null && filter.IdleDays == idle;

    /// <summary>The typed amounts and days, or what is wrong with them.</summary>
    private bool TryReadAmounts(out decimal? min, out decimal? max, out int? idle, out string error)
    {
        max = null;
        idle = null;
        error = CreditStatementFilters.AmountMessage;
        if (!TryReadAmount(MinAmountText, out min) || !TryReadAmount(MaxAmountText, out max)) return false;
        error = CreditStatementFilters.AmountOrderMessage;
        if (min > max) return false;
        error = CreditStatementFilters.IdleDaysMessage;
        if (!string.IsNullOrWhiteSpace(IdleDaysText))
        {
            if (!int.TryParse(IdleDaysText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var days)
                || days < CreditStatementFilters.MinIdleDays || days > CreditStatementFilters.MaxIdleDays) return false;
            idle = days;
        }
        error = string.Empty;
        return true;
    }

    private static bool TryReadAmount(string text, out decimal? amount)
    {
        amount = null;
        if (string.IsNullOrWhiteSpace(text)) return true;
        if (!decimal.TryParse(text.Trim(), NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands,
                CultureInfo.InvariantCulture, out var value)) return false;
        amount = value;
        return true;
    }

    // ── History date chips ─────────────────────────────────────
    public static DateRange RangeOf(CreditDateChoice choice, DateTime today)
    {
        var day = today.Date;
        return choice switch
        {
            CreditDateChoice.Today => DateRangePresets.Resolve(DateRangePreset.Today, day)!.Value,
            CreditDateChoice.Yesterday => DateRangePresets.Resolve(DateRangePreset.Yesterday, day)!.Value,
            CreditDateChoice.ThisWeek => new DateRange(day.AddDays(-(((int)day.DayOfWeek + 6) % 7)), day),
            CreditDateChoice.LastMonth => DateRangePresets.Resolve(DateRangePreset.LastMonth, day)!.Value,
            CreditDateChoice.ThisYear => new DateRange(OpeningStockRules.FinancialYearStart(day), day),
            _ => DateRangePresets.Resolve(DateRangePreset.ThisMonth, day)!.Value,
        };
    }

    private void UseCurrentMonth() => UseRange(RangeOf(CreditDateChoice.ThisMonth, IstDateTime.Today));

    private void UseRange(DateRange range)
    {
        DateFrom = range.From;
        DateTo = range.To;
    }

    /// <summary>
    /// One chip reads as active: the one clicked while it still matches, else This month, else the first match
    /// (on the 1st "Today" and "This month" are the same days).
    /// </summary>
    private void MarkDateChips()
    {
        var today = IstDateTime.Today;
        bool Matches(CreditDateChoice choice)
        {
            var range = RangeOf(choice, today);
            return range.From == DateFrom.Date && range.To == DateTo.Date;
        }

        CreditDateChoice? active = _dateChoice is { } picked && Matches(picked) ? picked
            : Matches(CreditDateChoice.ThisMonth) ? CreditDateChoice.ThisMonth
            : CreditStatementFilters.DateChoices.Select(c => (CreditDateChoice?)c.Choice).FirstOrDefault(c => Matches(c!.Value));
        foreach (var chip in DateChips) chip.IsActive = chip.Value == active?.ToString();
    }

    [RelayCommand]
    private Task SelectDateRangeAsync(CreditChip? chip)
    {
        if (chip == null) return Task.CompletedTask;
        _dateChoice = Enum.Parse<CreditDateChoice>(chip.Value);
        UseRange(RangeOf(_dateChoice.Value, IstDateTime.Today));
        MarkDateChips();   // the days may be unchanged (two chips can mean the same range)
        return ReloadFromFirstPageAsync();
    }

    // ── Clear ──────────────────────────────────────────────────
    protected override void ResetExtraFilters()
    {
        Silently(() =>
        {
            foreach (var chip in DirectionChips) chip.IsActive = chip.Value == CreditStatementConstants.DirectionAll;
            _status = CreditStatementConstants.StatusOpen;
            SelectedAge = AgeOptions[0];
            MinAmountText = string.Empty;
            MaxAmountText = string.Empty;
            IdleDaysText = string.Empty;
            SelectedSort = SortOptions[0];
            SelectedFlow = FlowOptions[0];
            SelectedMethod = MethodOptions[0];
            SelectedHistoryKind = AllKinds;
            UseAccount(null);
        });
        _dateChoice = null;
        UseCurrentMonth();
        MarkDateChips();
        MarkChips();
    }
}
