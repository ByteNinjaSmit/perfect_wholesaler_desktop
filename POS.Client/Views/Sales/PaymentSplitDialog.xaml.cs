using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Sales;

public partial class PaymentSplitDialog : Window
{
    private readonly decimal _grandTotal;
    private readonly ICashBankService? _cashBankService;
    private readonly string? _storeId;
    private readonly string _billType;
    private bool _suppressUpdate;

    public PaymentSplitResult? Result { get; private set; }

    // ERP sales settle in two tenders only: Cash and UPI.
    private const string CashMethodName   = "Cash";
    private const string UpiMethodName    = "UPI";
    private const string CreditMethodName = "Credit";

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
        string? storeId = null,
        string? billType = null)
    {
        InitializeComponent();
        _grandTotal      = grandTotal;
        _cashBankService = cashBankService;
        _storeId         = storeId;
        _billType        = string.IsNullOrWhiteSpace(billType) ? CashMethodName : billType;

        PrintTemplateCombo.ItemsSource = PrintTemplates;
        PrintTemplateCombo.SelectedIndex = 0;

        // Prefill the full bill amount into the tender that matches the selected
        // bill type: UPI → UPI box, Credit → Credit box (unpaid on customer
        // account), Cash (default) → Cash box. The user can still re-split.
        bool isUpi    = string.Equals(_billType, UpiMethodName,  System.StringComparison.OrdinalIgnoreCase);
        bool isCredit = string.Equals(_billType, CreditMethodName, System.StringComparison.OrdinalIgnoreCase);

        _suppressUpdate = true;
        CashAmountBox.Text        = (isUpi || isCredit ? 0m : grandTotal).ToString("F2");
        BankAmountBox.Text        = (isUpi ? grandTotal : 0m).ToString("F2");
        CreditAmountBox.Text      = (isCredit ? grandTotal : 0m).ToString("F2");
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
            var focusBox = isUpi ? BankAmountBox : isCredit ? CreditAmountBox : CashAmountBox;
            focusBox.Focus();
            focusBox.SelectAll();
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

        // Default each picker to the account this store last deposited into for
        // that tender; fall back to the first account when there is no memory yet.
        var (lastCashId, lastBankId) = DepositAccountPreferenceStore.Get(_storeId);

        CashAccountCombo.ItemsSource = cashAccounts;
        SelectAccountOrFirst(CashAccountCombo, cashAccounts, lastCashId);

        BankAccountCombo.ItemsSource = bankAccounts;
        SelectAccountOrFirst(BankAccountCombo, bankAccounts, lastBankId);
    }

    /// <summary>
    /// Select the account matching <paramref name="preferredId"/> if it is still
    /// in the list, otherwise the first account (nothing when the list is empty).
    /// </summary>
    private static void SelectAccountOrFirst(ComboBox combo, List<Account> accounts, string? preferredId)
    {
        if (accounts.Count == 0) { combo.SelectedIndex = -1; return; }

        var match = string.IsNullOrWhiteSpace(preferredId)
            ? null
            : accounts.FirstOrDefault(a => a.Id == preferredId);

        combo.SelectedItem = match ?? accounts[0];
    }

    private void UpdateTotals()
    {
        if (_suppressUpdate) return;

        decimal cash    = ParseDecimal(CashAmountBox?.Text);
        decimal bank    = ParseDecimal(BankAmountBox?.Text);
        decimal credit  = ParseDecimal(CreditAmountBox?.Text);
        decimal receive = cash + bank;
        decimal pending = _grandTotal - receive - credit;

        if (TotalPaymentText != null) TotalPaymentText.Text = _grandTotal.ToString("F2");
        if (TotalReceiveText != null) TotalReceiveText.Text = receive.ToString("F2");
        if (TotalPendingText != null)
        {
            TotalPendingText.Text = pending.ToString("F2");
        }
    }

    private void Amount_TextChanged(object sender, TextChangedEventArgs e)
    {
        // Validation: cash + UPI + credit can never exceed the bill total. Cap the box
        // being edited at (grandTotal − the sum of the other two tenders).
        if (!_suppressUpdate && sender is TextBox tb)
        {
            decimal typed      = ParseDecimal(tb.Text);
            decimal otherTwo   = SumExcept(tb);
            decimal maxAllowed = Math.Max(0m, _grandTotal - otherTwo);

            if (typed > maxAllowed)
            {
                _suppressUpdate = true;
                tb.Text = maxAllowed.ToString("F2");
                tb.CaretIndex = tb.Text.Length;
                _suppressUpdate = false;
            }

            // Editing a paid tender (cash/UPI) pushes the unpaid remainder onto Credit,
            // so the customer's outstanding balance stays consistent automatically.
            if (!ReferenceEquals(tb, CreditAmountBox))
            {
                decimal cash   = ParseDecimal(CashAmountBox?.Text);
                decimal bank   = ParseDecimal(BankAmountBox?.Text);
                decimal credit = Math.Max(0m, _grandTotal - cash - bank);

                _suppressUpdate = true;
                CreditAmountBox.Text = credit.ToString("F2");
                _suppressUpdate = false;
            }
        }

        UpdateTotals();
    }

    /// <summary>Sum of the two tender boxes other than the one being edited.</summary>
    private decimal SumExcept(TextBox edited)
    {
        decimal sum = 0m;
        if (!ReferenceEquals(edited, CashAmountBox))   sum += ParseDecimal(CashAmountBox?.Text);
        if (!ReferenceEquals(edited, BankAmountBox))   sum += ParseDecimal(BankAmountBox?.Text);
        if (!ReferenceEquals(edited, CreditAmountBox)) sum += ParseDecimal(CreditAmountBox?.Text);
        return sum;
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
        decimal cash   = Math.Max(0, ParseDecimal(CashAmountBox.Text));
        decimal bank   = Math.Max(0, ParseDecimal(BankAmountBox.Text));
        decimal credit = Math.Max(0, ParseDecimal(CreditAmountBox.Text));
        int printCount = int.TryParse(PrintCountBox.Text, out var p) ? Math.Max(1, p) : 1;

        var cashAccount = CashAccountCombo.SelectedItem as Account;
        var bankAccount = BankAccountCombo.SelectedItem as Account;

        // Remember the deposit accounts actually used by a paid tender so the next
        // bill for this store pre-selects them. A tender left at 0 does not update
        // its memory.
        DepositAccountPreferenceStore.Remember(
            _storeId,
            cash > 0 ? cashAccount?.Id : null,
            bank > 0 ? bankAccount?.Id : null);

        Result = new PaymentSplitResult
        {
            CashAmount        = cash,
            BankAmount        = bank,
            CreditAmount      = credit,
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
