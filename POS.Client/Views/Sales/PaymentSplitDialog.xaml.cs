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
        SelectAccountOrFirst(CashAccountCombo, cashAccounts, lastCashId, _storeId);

        BankAccountCombo.ItemsSource = bankAccounts;
        SelectAccountOrFirst(BankAccountCombo, bankAccounts, lastBankId, _storeId);
    }

    /// <summary>
    /// Select the account matching <paramref name="preferredId"/> if it is still
    /// in the list, otherwise the first account (nothing when the list is empty).
    /// </summary>
    private static void SelectAccountOrFirst(ComboBox combo, List<Account> accounts, string? preferredId, string? storeId = null)
    {
        if (accounts.Count == 0) { combo.SelectedIndex = -1; return; }

        // A remembered account is only honoured while it is still valid for this scope:
        // central / warehouse bills (no store) must not default to a store's own drawer,
        // and a store must not default to another store's drawer. Head-office accounts
        // (no store) are valid everywhere.
        bool InScope(Account a) => string.IsNullOrWhiteSpace(storeId)
            ? string.IsNullOrEmpty(a.ScopeStoreId)
            : string.IsNullOrEmpty(a.ScopeStoreId) || a.ScopeStoreId == storeId;

        var match = string.IsNullOrWhiteSpace(preferredId)
            ? null
            : accounts.FirstOrDefault(a => a.Id == preferredId && InScope(a));

        // No memory yet: prefer the account that belongs to THIS store (its own drawer / UPI)
        // over whichever account sorts first (often a head-office account).
        var storeOwn = string.IsNullOrWhiteSpace(storeId)
            ? null
            : accounts.FirstOrDefault(a => a.ScopeStoreId == storeId);

        // Central / warehouse scope with no memory: prefer a head-office account.
        var headOffice = string.IsNullOrWhiteSpace(storeId)
            ? accounts.FirstOrDefault(a => string.IsNullOrEmpty(a.ScopeStoreId))
            : null;

        combo.SelectedItem = match ?? storeOwn ?? headOffice ?? accounts[0];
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
        // The three tenders always add up to the bill total. Whichever box is edited is
        // capped at the bill total; the other tenders are rebalanced automatically so
        // the amount typed is never silently reset (B-10):
        //   - edit Cash or UPI  -> the other paid tender shrinks if needed, Credit = remainder
        //   - edit Credit       -> Cash (then UPI) shrinks to make room
        if (!_suppressUpdate && sender is TextBox tb)
        {
            _suppressUpdate = true;
            try
            {
                decimal typed = Math.Min(Math.Max(0m, ParseDecimal(tb.Text)), _grandTotal);
                if (typed != ParseDecimal(tb.Text))
                {
                    tb.Text = typed.ToString("F2");
                    tb.CaretIndex = tb.Text.Length;
                }

                decimal cash   = ParseDecimal(CashAmountBox?.Text);
                decimal bank   = ParseDecimal(BankAmountBox?.Text);
                decimal credit = ParseDecimal(CreditAmountBox?.Text);

                if (ReferenceEquals(tb, CreditAmountBox))
                {
                    decimal room = _grandTotal - typed;
                    if (cash + bank > room)
                    {
                        cash = Math.Max(0m, Math.Min(cash, room - bank));
                        bank = Math.Max(0m, Math.Min(bank, room - cash));
                    }
                    CashAmountBox!.Text = cash.ToString("F2");
                    BankAmountBox!.Text = bank.ToString("F2");
                }
                else
                {
                    if (ReferenceEquals(tb, CashAmountBox)) { cash = typed; bank = Math.Min(bank, _grandTotal - cash); BankAmountBox!.Text = bank.ToString("F2"); }
                    else                                    { bank = typed; cash = Math.Min(cash, _grandTotal - bank); CashAmountBox!.Text = cash.ToString("F2"); }
                    // Unpaid remainder lands on Credit so the customer's due stays consistent.
                    CreditAmountBox!.Text = Math.Max(0m, _grandTotal - cash - bank).ToString("F2");
                }
            }
            finally { _suppressUpdate = false; }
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
