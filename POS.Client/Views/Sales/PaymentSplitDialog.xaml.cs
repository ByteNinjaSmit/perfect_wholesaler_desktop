using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using POS.Client.Models;

namespace POS.Client.Views.Sales;

public partial class PaymentSplitDialog : Window
{
    private readonly decimal _grandTotal;
    private bool _suppressUpdate;

    public PaymentSplitResult? Result { get; private set; }

    private static readonly List<string> CashAccounts = new()
    {
        "Cash in Hand", "Petty Cash", "Counter Cash"
    };

    private static readonly List<string> BankAccounts = new()
    {
        "Saving Bank Account", "Current Account", "HDFC Bank", "SBI Bank", "ICICI Bank"
    };

    private static readonly List<string> PrintTemplates = new()
    {
        "rptSaleBill_Perfect mens.rpt",
        "rptSaleBill_A5.rpt",
        "rptSaleBill_Thermal.rpt",
    };

    public PaymentSplitDialog(decimal grandTotal, bool triggerPrint = false)
    {
        InitializeComponent();
        _grandTotal = grandTotal;

        CashAccountCombo.ItemsSource   = CashAccounts;
        CashAccountCombo.SelectedIndex = 0;
        BankAccountCombo.ItemsSource   = BankAccounts;
        BankAccountCombo.SelectedIndex = 0;
        PrintTemplateCombo.ItemsSource = PrintTemplates;
        PrintTemplateCombo.SelectedIndex = 0;

        _suppressUpdate = true;
        CashAmountBox.Text        = grandTotal.ToString("F2");
        BankAmountBox.Text        = "0.00";
        PrintCountBox.Text        = "1";
        PrintTemplateNameBox.Text = PrintTemplates[0].Replace(".rpt", string.Empty);
        _suppressUpdate = false;

        UpdateTotals();

        if (triggerPrint)
        {
            PrintSection.Visibility = Visibility.Visible;
            BottomPad.Visibility    = Visibility.Collapsed;
        }

        Loaded += (_, _) => { CashAmountBox.Focus(); CashAmountBox.SelectAll(); };
    }

    private void UpdateTotals()
    {
        if (_suppressUpdate) return;

        decimal cash    = ParseDecimal(CashAmountBox?.Text);
        decimal bank    = ParseDecimal(BankAmountBox?.Text);
        decimal receive = cash + bank;
        decimal pending = _grandTotal - receive;

        if (TotalPaymentText != null) TotalPaymentText.Text = _grandTotal.ToString("F2");
        if (TotalReceiveText != null) TotalReceiveText.Text = receive.ToString("F2");
        if (TotalPendingText != null)
        {
            TotalPendingText.Text       = pending.ToString("F2");
            TotalPendingText.Foreground = pending > 0.005m
                ? new SolidColorBrush(Color.FromRgb(0xFF, 0x80, 0x80))
                : new SolidColorBrush(Color.FromRgb(0x69, 0xF0, 0xAE));
        }
    }

    private void Amount_TextChanged(object sender, TextChangedEventArgs e) => UpdateTotals();

    private void AmountBox_GotFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox tb) tb.SelectAll();
    }

    private void PrintTemplateCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PrintTemplateCombo.SelectedItem is string template && PrintTemplateNameBox != null)
            PrintTemplateNameBox.Text = template.Replace(".rpt", string.Empty);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        decimal cash  = Math.Max(0, ParseDecimal(CashAmountBox.Text));
        decimal bank  = Math.Max(0, ParseDecimal(BankAmountBox.Text));
        int printCount = int.TryParse(PrintCountBox.Text, out var p) ? Math.Max(1, p) : 1;

        Result = new PaymentSplitResult
        {
            CashAmount        = cash,
            BankAmount        = bank,
            CashAccountName   = CashAccountCombo.SelectedItem?.ToString() ?? "Cash in Hand",
            BankAccountName   = BankAccountCombo.SelectedItem?.ToString() ?? "Saving Bank Account",
            PrintTemplateName = PrintTemplateNameBox.Text.Trim(),
            PrintCount        = printCount,
        };

        DialogResult = true;
        Close();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DialogResult = false;
            Close();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && e.Source is not TextBox)
        {
            Save_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }
        base.OnPreviewKeyDown(e);
    }

    private static decimal ParseDecimal(string? text)
        => decimal.TryParse(text, out var v) ? v : 0m;
}
