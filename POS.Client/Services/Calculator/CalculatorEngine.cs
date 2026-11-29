using POS.Client.Constants;

namespace POS.Client.Services.Calculator;

/// <summary>
/// State machine behind the general calculator keypad (desk-calculator semantics: chained
/// operators evaluate left to right, "5 + =" doubles, repeated operator keys replace the pending
/// one). UI-free; the view model forwards key presses and reads <see cref="Display"/> and
/// <see cref="Expression"/>.
/// </summary>
public sealed class CalculatorEngine
{
    private string _entry = CalculatorConstants.Zero;
    private decimal? _accumulator;
    private CalculatorOperator? _pending;
    private string _expression = string.Empty;
    private string? _error;

    /// <summary>An operator was just pressed (a second operator key replaces it).</summary>
    private bool _awaitingOperand;

    /// <summary>The entry is a computed value; the next digit starts a new number.</summary>
    private bool _replaceOnType;

    /// <summary>The entry is the result of "=" (the next digit also starts a fresh expression).</summary>
    private bool _showingResult;

    /// <summary>Number on the main display, or the error message.</summary>
    public string Display => _error ?? _entry;

    /// <summary>Small line above the display, e.g. "120 × 3 =".</summary>
    public string Expression => _expression;

    public bool IsError => _error is not null;

    /// <summary>True in the freshly-cleared state.</summary>
    public bool IsCleared => _error is null && _pending is null && _expression.Length == 0
                             && _entry == CalculatorConstants.Zero;

    // ── Entry editing ───────────────────────────────────────────────────────────

    public void InputDigit(int digit)
    {
        if (digit is < 0 or > 9) return;
        BeginTyping();

        var d = (char)('0' + digit);
        if (_entry == CalculatorConstants.Zero) _entry = d.ToString();
        else if (_entry == CalculatorConstants.NegativePrefix + CalculatorConstants.Zero)
            _entry = CalculatorConstants.NegativePrefix + d;
        else if (DigitCount(_entry) < CalculatorConstants.MaxEntryDigits) _entry += d;
    }

    public void InputDecimalPoint()
    {
        BeginTyping();
        if (!_entry.Contains(CalculatorConstants.DecimalSeparator))
            _entry += CalculatorConstants.DecimalSeparator;
    }

    public void Backspace()
    {
        if (_error is not null) { Clear(); return; }
        if (_replaceOnType || _awaitingOperand || _showingResult) return;

        _entry = _entry.Length > 1 ? _entry[..^1] : CalculatorConstants.Zero;
        if (_entry is CalculatorConstants.NegativePrefix) _entry = CalculatorConstants.Zero;
    }

    /// <summary>CE: wipes the current entry only (everything after an error or result).</summary>
    public void ClearEntry()
    {
        if (_error is not null || _showingResult) { Clear(); return; }
        _entry = CalculatorConstants.Zero;
        _awaitingOperand = false;
        _replaceOnType = false;
    }

    /// <summary>C: resets the whole calculation.</summary>
    public void Clear()
    {
        _entry = CalculatorConstants.Zero;
        _accumulator = null;
        _pending = null;
        _expression = string.Empty;
        _error = null;
        _awaitingOperand = false;
        _replaceOnType = false;
        _showingResult = false;
    }

    public void ToggleSign()
    {
        if (_error is not null || _entry == CalculatorConstants.Zero) return;

        _entry = _entry.StartsWith(CalculatorConstants.NegativePrefix)
            ? _entry[CalculatorConstants.NegativePrefix.Length..]
            : CalculatorConstants.NegativePrefix + _entry;
        _awaitingOperand = false;
    }

    // ── Operations ──────────────────────────────────────────────────────────────

    public void SetOperator(CalculatorOperator op)
    {
        if (_error is not null) return;

        if (_pending is not null && !_awaitingOperand)
        {
            // Chained operators: fold the pending operation before queueing the new one.
            if (!TryCommitPending(out _)) return;
        }
        else if (_pending is null)
        {
            _accumulator = ParseEntry();
        }

        _pending = op;
        _awaitingOperand = true;
        _replaceOnType = true;
        _showingResult = false;
        _expression = $"{CalculatorMath.FormatPlain(_accumulator ?? 0m)} {CalculatorMath.Symbol(op)}";
    }

    public void Percent()
    {
        if (_error is not null) return;

        var value = CalculatorMath.PercentValue(ParseEntry(), _accumulator, _pending);
        _entry = CalculatorMath.FormatPlain(value);
        _awaitingOperand = false;
        _replaceOnType = true;
    }

    public void Evaluate()
    {
        if (_error is not null) return;

        if (_pending is not { } op)
        {
            _expression = $"{_entry} =";
            _replaceOnType = true;
            _showingResult = true;
            return;
        }

        var left = _accumulator ?? 0m;
        var right = ParseEntry();
        var expression = $"{CalculatorMath.FormatPlain(left)} {CalculatorMath.Symbol(op)} {CalculatorMath.FormatPlain(right)} =";

        if (!CalculatorMath.TryApply(left, op, right, out var result, out var error))
        {
            SetError(error);
            return;
        }

        _entry = CalculatorMath.FormatPlain(result);
        _accumulator = null;
        _pending = null;
        _expression = expression;
        _awaitingOperand = false;
        _replaceOnType = true;
        _showingResult = true;
    }

    /// <summary>
    /// Routes one typed character (digit, '.', operator, '%', '=', Enter) to the matching action.
    /// Returns false for characters the calculator does not use.
    /// </summary>
    public bool PressChar(char c)
    {
        if (c is >= '0' and <= '9') { InputDigit(c - '0'); return true; }

        switch (c)
        {
            case '.':
            case ',':
                InputDecimalPoint();
                return true;
            case '%':
                Percent();
                return true;
            case '=':
            case '\r':
            case '\n':
                Evaluate();
                return true;
        }

        if (!CalculatorMath.TryParseOperator(c, out var op)) return false;
        SetOperator(op);
        return true;
    }

    // ── Internals ───────────────────────────────────────────────────────────────

    private void BeginTyping()
    {
        if (_error is not null) Clear();

        if (_showingResult)
        {
            _expression = string.Empty;
            _showingResult = false;
        }

        if (_replaceOnType)
        {
            _entry = CalculatorConstants.Zero;
            _replaceOnType = false;
        }

        _awaitingOperand = false;
    }

    private bool TryCommitPending(out string error)
    {
        error = string.Empty;
        if (_pending is not { } op) return true;

        if (!CalculatorMath.TryApply(_accumulator ?? 0m, op, ParseEntry(), out var result, out error))
        {
            SetError(error);
            return false;
        }

        _accumulator = result;
        _entry = CalculatorMath.FormatPlain(result);
        return true;
    }

    private void SetError(string message)
    {
        _error = message;
        _accumulator = null;
        _pending = null;
        _expression = string.Empty;
        _awaitingOperand = false;
        _replaceOnType = false;
        _showingResult = false;
    }

    private decimal ParseEntry()
        => CalculatorMath.TryParseNumber(_entry, out var value) ? value : 0m;

    private static int DigitCount(string entry) => entry.Count(char.IsDigit);
}
