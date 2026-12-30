using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;

namespace POS.Client.Views.Cash;

/// <summary>
/// Reusable Indian-denomination counter. Live-totals note counts plus a coins
/// rupee amount. Used by open / close session dialogs (editable) and the detail
/// window (read-only). Coins field carries the total ₹ value of all coins.
/// </summary>
public partial class DenominationControl : UserControl
{
    /// <summary>Raised whenever the counted total changes (live difference updates).</summary>
    public event Action? TotalChanged;

    /// <summary>Counts to show; null leaves the boxes as they are.</summary>
    public static readonly DependencyProperty ValuesProperty =
        DependencyProperty.Register(nameof(Values), typeof(Denomination), typeof(DenominationControl),
            new PropertyMetadata(null, (d, e) => ((DenominationControl)d).SetValues(e.NewValue as Denomination)));

    public Denomination? Values
    {
        get => (Denomination?)GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    /// <summary>Shows a saved count: the boxes cannot be typed in.</summary>
    public bool ReadOnly { set => SetReadOnly(value); }

    public DenominationControl()
    {
        InitializeComponent();
        foreach (var tb in AllBoxes())
        {
            tb.TextChanged += (_, _) => Recompute();
            tb.PreviewKeyDown += Box_PreviewKeyDown;
        }
        Recompute();
    }

    // Enter / NumPad-Enter → jump to the next count box (wraps at the last),
    // selecting its text so the next keystroke overwrites it.
    private void Box_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || sender is not Controls.NumericTextBox current) return;
        e.Handled = true;

        var boxes = AllBoxes();
        var idx = System.Array.IndexOf(boxes, current);
        if (idx < 0) return;

        for (var step = 1; step <= boxes.Length; step++)
        {
            var next = boxes[(idx + step) % boxes.Length];
            if (next.IsReadOnly || !next.IsEnabled || !next.Focusable) continue;
            next.Focus();
            next.SelectAll();
            break;
        }
    }

    private Controls.NumericTextBox[] AllBoxes() =>
        new[] { TbN500, TbN200, TbN100, TbN50, TbN20, TbN10, TbCoins };

    // Counts can never be negative (guards pasted values that bypass the key filter).
    private static int I(TextBox tb) => int.TryParse(tb.Text, out var v) ? Math.Max(0, v) : 0;
    private static decimal D(TextBox tb) => decimal.TryParse(tb.Text, out var v) ? Math.Max(0m, v) : 0m;

    private void Recompute()
    {
        SubN500.Text = (500m * I(TbN500)).ToString("0");
        SubN200.Text = (200m * I(TbN200)).ToString("0");
        SubN100.Text = (100m * I(TbN100)).ToString("0");
        SubN50.Text = (50m * I(TbN50)).ToString("0");
        SubN20.Text = (20m * I(TbN20)).ToString("0");
        SubN10.Text = (10m * I(TbN10)).ToString("0");
        SubCoins.Text = D(TbCoins).ToString("0.##");
        TotalText.Text = SessionMoney.Full(Total());
        TotalChanged?.Invoke();
    }

    public decimal Total() =>
        500m * I(TbN500) + 200m * I(TbN200) + 100m * I(TbN100)
        + 50m * I(TbN50) + 20m * I(TbN20) + 10m * I(TbN10) + D(TbCoins);

    public DenominationPayload GetPayload() => new()
    {
        Notes500 = I(TbN500),
        Notes200 = I(TbN200),
        Notes100 = I(TbN100),
        Notes50 = I(TbN50),
        Notes20 = I(TbN20),
        Notes10 = I(TbN10),
        Coins = D(TbCoins),
    };

    public void SetValues(Denomination? d)
    {
        if (d == null) return;
        TbN500.Text = d.Notes500.ToString();
        TbN200.Text = d.Notes200.ToString();
        TbN100.Text = d.Notes100.ToString();
        TbN50.Text = d.Notes50.ToString();
        TbN20.Text = d.Notes20.ToString();
        TbN10.Text = d.Notes10.ToString();
        TbCoins.Text = d.Coins.ToString("0.##");
        Recompute();
    }

    public void SetReadOnly(bool readOnly)
    {
        foreach (var tb in AllBoxes()) tb.IsReadOnly = readOnly;
    }
}
