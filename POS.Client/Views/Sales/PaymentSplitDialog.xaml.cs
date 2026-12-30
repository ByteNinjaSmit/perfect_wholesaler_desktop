using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using POS.Client.Constants;
using POS.Client.Helpers;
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
    private readonly Func<string?, Task<LookupResult<List<Account>>>>? _accountLoader;
    private bool _suppressUpdate;
    // Outgoing (supplier) payment: wording flips and a selected account's balance caps each paid tender.
    private readonly bool _isSupplierPayment;
    // Balances from the offline cache are last-known only: never block Save on them.
    private bool _balancesStale;

    // Credit bill and supplier payment: the unpaid rest belongs on Credit. Every other bill keeps the
    // rest between Cash and UPI, and Credit holds only what the user enters there.
    private bool _creditTakesRemainder;
    private readonly PaymentTender _mainPaidTender;
    private TenderPrefill _split;
    private TenderPrefill _splitBeforeEdit;
    private PaymentTender? _editedTender;

    public PaymentSplitResult? Result { get; private set; }

    // ERP sales settle in two tenders only: Cash and UPI.
    private const string CashMethodName   = "Cash";
    private const string UpiMethodName    = "UPI";
    private const string CreditMethodName = "Credit";

    // Keys in Views/Common/AccountPickerTemplates.xaml.
    private const string AccountNameTemplateKey    = "AccountNameTemplate";
    private const string AccountBalanceTemplateKey = "AccountBalanceTemplate";

    public PaymentSplitDialog(
        decimal grandTotal,
        bool triggerPrint = false,
        ICashBankService? cashBankService = null,
        string? storeId = null,
        string? billType = null,
        Func<string?, Task<LookupResult<List<Account>>>>? accountLoader = null,
        bool isSupplierPayment = false,
        TenderPrefill? prefill = null)
    {
        InitializeComponent();
        _isSupplierPayment = isSupplierPayment;
        if (isSupplierPayment) ApplySupplierWording();
        _grandTotal      = grandTotal;
        _cashBankService = cashBankService;
        _storeId         = storeId;
        _accountLoader   = accountLoader;
        _billType        = string.IsNullOrWhiteSpace(billType) ? CashMethodName : billType;

        // Starting split. Default: the full bill in the tender of the selected bill type (Cash,
        // UPI → bank, Credit → unpaid on the customer account). A caller that knows more (Warehouse
        // Selling: typed deposit, Credit checkbox) passes its own prefill. The user can still re-split.
        var start = prefill ?? PaymentTenderPrefill.Compute(grandTotal, _billType, false, null);

        _split                = start;
        _creditTakesRemainder = isSupplierPayment || (start.Credit > 0m && start.Cash + start.Bank == 0m);
        _mainPaidTender       = start.Bank > 0m || string.Equals(_billType.Trim(), UpiMethodName, StringComparison.OrdinalIgnoreCase)
            ? PaymentTender.Bank : PaymentTender.Cash;

        _suppressUpdate = true;
        CashAmountBox.Text        = start.Cash.ToString("F2");
        BankAmountBox.Text        = start.Bank.ToString("F2");
        CreditAmountBox.Text      = start.Credit.ToString("F2");
        PrintCountBox.Text        = "1";
        _suppressUpdate = false;

        UpdateTotals();

        if (triggerPrint)
        {
            PrintSection.Visibility = Visibility.Visible;
            BottomPad.Visibility    = Visibility.Collapsed;
        }

        Loaded += async (_, _) =>
        {
            var focusBox = start.Cash > 0m ? CashAmountBox
                : start.Bank > 0m ? BankAmountBox
                : start.Credit > 0m ? CreditAmountBox : CashAmountBox;
            focusBox.Focus();
            focusBox.SelectAll();
            await LoadAccountsAsync();
        };
    }

    /// <summary>Switch the customer-facing wording to supplier-payment wording and show balances in the pickers.</summary>
    private void ApplySupplierWording()
    {
        Title                    = "Pay Supplier & Save";
        TotalReceiveLabel.Text   = "Total Paid";
        AccountCaption.Text      = "Pay from account (balance)";
        CreditNote.Text          = "Payable to supplier";
        ShowAccountsAs(AccountBalanceTemplateKey);
    }

    /// <summary>Both pickers list their accounts with the same shared template.</summary>
    private void ShowAccountsAs(string templateKey)
    {
        var template = (DataTemplate)FindResource(templateKey);
        CashAccountCombo.ItemTemplate = template;
        BankAccountCombo.ItemTemplate = template;
    }

    /// <summary>
    /// Populate the cash and UPI/bank account pickers from Cash &amp; Bank — through the
    /// optional loader (offline billing cache on Sale Invoice / Sale Return), else the
    /// service directly. Non-fatal: if nothing loads the combos stay empty and the
    /// sale posts with method-only splits (server auto-routes).
    /// </summary>
    private async Task LoadAccountsAsync()
    {
        List<Account> accounts;
        if (_accountLoader != null)
        {
            LookupResult<List<Account>> loaded;
            try { loaded = await _accountLoader(_storeId); }
            catch { return; }
            accounts = loaded.Value;
            _balancesStale = loaded.FromCache;
            // Old offline-cache files carry no balances (all 0): show plain names, not a misleading "(₹0.00)".
            if (_isSupplierPayment && loaded.FromCache && accounts.Count > 0 && accounts.All(a => a.CurrentBalance == 0m))
                ShowAccountsAs(AccountNameTemplateKey);
            if (loaded.FromCache && accounts.Count > 0)
            {
                OfflineAccountsHint.Text       = BillingCachePolicy.OfflineAccountsHint;
                OfflineAccountsHint.Visibility = Visibility.Visible;
            }
        }
        else if (_cashBankService != null)
        {
            accounts = await _cashBankService.GetAccountsAsync(_storeId);
        }
        else return;

        if (accounts.Count == 0) return;

        var cashAccounts = accounts.Where(a => a.IsCash).ToList();
        var bankAccounts = accounts.Where(a => !a.IsCash).ToList();

        // Default each picker to the account this store last deposited into for
        // that tender; see DepositAccountSelector for the fallback order.
        // Supplier payments are outflows: the remembered *customer deposit* accounts do not apply, so
        // they get the plain store default (null preference) and never write to that memory.
        var (lastCashId, lastBankId) = _isSupplierPayment
            ? ((string?)null, (string?)null)
            : DepositAccountPreferenceStore.Get(_storeId);

        CashAccountCombo.ItemsSource = cashAccounts;
        CashAccountCombo.SelectedItem = DepositAccountSelector.Pick(cashAccounts, lastCashId, _storeId);

        BankAccountCombo.ItemsSource = bankAccounts;
        BankAccountCombo.SelectedItem = DepositAccountSelector.Pick(bankAccounts, lastBankId, _storeId);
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

        RefreshBalanceWarning();
    }

    private void AccountCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => RefreshBalanceWarning();

    /// <summary>
    /// Supplier payments only: a paid tender above the selected account's balance would overdraw it
    /// (the server rejects that too). Returns the message, or null when every tender is covered.
    /// </summary>
    private string? GetOverdrawMessage()
    {
        if (!_isSupplierPayment || _balancesStale) return null;

        var problems = new List<string>();
        void Check(string label, decimal amount, Account? account)
        {
            if (amount > 0 && account != null && amount > account.CurrentBalance)
                problems.Add($"{label}: {amount:N2} exceeds the balance of {account.Name} ({account.CurrentBalance:N2}).");
        }
        Check(CashMethodName, ParseDecimal(CashAmountBox?.Text), CashAccountCombo?.SelectedItem as Account);
        Check(UpiMethodName,  ParseDecimal(BankAmountBox?.Text), BankAccountCombo?.SelectedItem as Account);
        return problems.Count == 0 ? null : string.Join("\n", problems);
    }

    /// <summary>
    /// Supplier payments only: every rupee of the bill must be a Cash/UPI tender or Credit (payable).
    /// Returns the message while something is left unaccounted, else null.
    /// </summary>
    private string? GetUnaccountedMessage()
    {
        if (!_isSupplierPayment) return null;
        decimal pending = _grandTotal - ParseDecimal(CashAmountBox?.Text) - ParseDecimal(BankAmountBox?.Text) - ParseDecimal(CreditAmountBox?.Text);
        return Math.Abs(pending) > 0.005m
            ? $"{Math.Abs(pending):N2} is {(pending > 0 ? "not yet allocated" : "over the bill total")}. Pay it by Cash/UPI or leave it as Credit (payable)."
            : null;
    }

    private string? GetBlockingMessage() => GetOverdrawMessage() ?? GetUnaccountedMessage();

    private void RefreshBalanceWarning()
    {
        if (BalanceWarningText == null) return;
        var message = GetBlockingMessage();
        BalanceWarningText.Text       = message ?? string.Empty;
        BalanceWarningText.Visibility = message == null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Amount_TextChanged(object sender, TextChangedEventArgs e)
    {
        // The three tenders always add up to the bill total; PaymentTenderRebalancer holds the rule.
        if (!_suppressUpdate && sender is TextBox tb)
        {
            _suppressUpdate = true;
            try
            {
                var edited = ReferenceEquals(tb, CreditAmountBox) ? PaymentTender.Credit
                    : ReferenceEquals(tb, BankAmountBox) ? PaymentTender.Bank : PaymentTender.Cash;
                if (_editedTender != edited)
                {
                    _editedTender = edited;
                    _splitBeforeEdit = _split;
                }
                // An amount typed into Credit is the user's own: from here on it stays as typed.
                if (edited == PaymentTender.Credit && !_isSupplierPayment) _creditTakesRemainder = false;

                decimal typed = ParseDecimal(tb.Text);
                _split = PaymentTenderRebalancer.Rebalance(
                    _grandTotal, _splitBeforeEdit, edited, typed, _creditTakesRemainder, _mainPaidTender);

                ShowAmount(CashAmountBox, PaymentTender.Cash, _split.Cash);
                ShowAmount(BankAmountBox, PaymentTender.Bank, _split.Bank);
                ShowAmount(CreditAmountBox, PaymentTender.Credit, _split.Credit);

                // The edited box keeps the text as typed unless the amount had to be capped.
                void ShowAmount(TextBox box, PaymentTender tender, decimal amount)
                {
                    if (tender == edited && amount == typed) return;
                    box.Text = amount.ToString("F2");
                    if (tender == edited) box.CaretIndex = box.Text.Length;
                }
            }
            finally { _suppressUpdate = false; }
        }

        UpdateTotals();
    }

    private void AmountBox_GotFocus(object sender, RoutedEventArgs e)
    {
        _editedTender = null;   // a new edit starts from the split now on screen
        if (sender is TextBox tb) tb.SelectAll();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        decimal cash   = Math.Max(0, ParseDecimal(CashAmountBox.Text));
        decimal bank   = Math.Max(0, ParseDecimal(BankAmountBox.Text));
        decimal credit = Math.Max(0, ParseDecimal(CreditAmountBox.Text));
        int printCount = int.TryParse(PrintCountBox.Text, out var p) ? Math.Max(1, p) : 1;

        var cashAccount = CashAccountCombo.SelectedItem as Account;
        var bankAccount = BankAccountCombo.SelectedItem as Account;

        // Insufficient account balance blocks Save (supplier payments); the warning above says which tender.
        if (GetBlockingMessage() != null)
        {
            RefreshBalanceWarning();
            return;
        }

        // Remember the deposit accounts actually used by a paid tender so the next
        // bill for this store pre-selects them. A tender left at 0 does not update
        // its memory.
        if (!_isSupplierPayment)
        {
            DepositAccountPreferenceStore.Remember(
                _storeId,
                cash > 0 ? cashAccount?.Id : null,
                bank > 0 ? bankAccount?.Id : null);
        }

        Result = new PaymentSplitResult
        {
            CashAmount        = cash,
            BankAmount        = bank,
            CreditAmount      = credit,
            CashAccountName   = cashAccount?.Name ?? CashMethodName,
            BankAccountName   = bankAccount?.Name ?? UpiMethodName,
            CashAccountId     = cashAccount?.Id,
            BankAccountId     = bankAccount?.Id,
            BankAccountType   = bankAccount?.Type,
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
