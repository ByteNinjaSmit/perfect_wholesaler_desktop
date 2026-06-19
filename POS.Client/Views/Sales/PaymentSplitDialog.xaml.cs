using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Sales;

public partial class PaymentSplitDialog : Window
{
    private readonly decimal _grandTotal;
    private readonly ICashBankService? _cashBankService;
    private readonly string? _storeId;
    private bool _suppressUpdate;

    public PaymentSplitResult? Result { get; private set; }

    // ERP sales settle in two tenders only: Cash and UPI.
    private const string CashMethodName = "Cash";
    private const string UpiMethodName  = "UPI";

    private static readonly List<string> PrintTemplates = new()
    {
        "rptSaleBill_Perfect mens.rpt",
        "rptSaleBill_A5.rpt",
        "rptSaleBill_Thermal.rpt",
    };

    public PaymentSplitDialog(
        decimal grandTotal,
        bool triggerPrint = false,
        ICashBankService? cashBankService = null,
        string? storeId = null)
    {
        InitializeComponent();
        _grandTotal      = grandTotal;
        _cashBankService = cashBankService;
        _storeId         = storeId;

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

        Loaded += async (_, _) =>
        {
            CashAmountBox.Focus();
            CashAmountBox.SelectAll();
            await LoadAccountsAsync();
        };
    }

    /// <summary>
    /// Populate the cash and UPI/bank account pickers from Cash &amp; Bank.
    /// Non-fatal: if the service is unavailable the combos stay empty and the
    /// sale posts with method-only splits (server auto-routes).
    /// </summary>
    private async Task LoadAccountsAsync()
    {
        if (_cashBankService == null) return;

        var accounts = await _cashBankService.GetAccountsAsync(_storeId);
        if (accounts.Count == 0) return;

        var cashAccounts = accounts.Where(a => a.IsCash).ToList();
        var bankAccounts = accounts.Where(a => !a.IsCash).ToList();

        CashAccountCombo.ItemsSource = cashAccounts;
        if (cashAccounts.Count > 0) CashAccountCombo.SelectedIndex = 0;

        BankAccountCombo.ItemsSource = bankAccounts;
        if (bankAccounts.Count > 0) BankAccountCombo.SelectedIndex = 0;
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
            TotalPendingText.Text = pending.ToString("F2");
        }
    }

    private void Amount_TextChanged(object sender, TextChangedEventArgs e)
    {
        // Validation: the received amount can never exceed the bill total. Cap the box
        // being edited at (grandTotal − the other tender) so cash + bank ≤ grandTotal.
        if (!_suppressUpdate && sender is TextBox tb)
        {
            decimal typed = ParseDecimal(tb.Text);
            decimal other = ReferenceEquals(tb, CashAmountBox)
                ? ParseDecimal(BankAmountBox?.Text)
                : ParseDecimal(CashAmountBox?.Text);
            decimal maxAllowed = Math.Max(0m, _grandTotal - other);

            if (typed > maxAllowed)
            {
                _suppressUpdate = true;
                tb.Text = maxAllowed.ToString("F2");
                tb.CaretIndex = tb.Text.Length;
                _suppressUpdate = false;
            }
        }

        UpdateTotals();
    }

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

        var cashAccount = CashAccountCombo.SelectedItem as Account;
        var bankAccount = BankAccountCombo.SelectedItem as Account;

        Result = new PaymentSplitResult
        {
            CashAmount        = cash,
            BankAmount        = bank,
            CashAccountName   = cashAccount?.Name ?? CashMethodName,
            BankAccountName   = bankAccount?.Name ?? UpiMethodName,
            CashAccountId     = cashAccount?.Id,
            BankAccountId     = bankAccount?.Id,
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
        else if (e.Key == Key.Enter)
        {
            // Enter saves from anywhere in the dialog, including the amount
            // text boxes (commit their pending edit before reading values).
            if (e.OriginalSource is TextBox tb)
            {
                var binding = tb.GetBindingExpression(TextBox.TextProperty);
                binding?.UpdateSource();
            }
            Save_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }
        base.OnPreviewKeyDown(e);
    }

    private static decimal ParseDecimal(string? text)
        => decimal.TryParse(text, out var v) ? v : 0m;
}
