using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Sales;

/// <summary>
/// Asks which Cash &amp; Bank account a sale-return refund is paid out of.
/// Shown when the settlement direction is refund_to_customer and the tender is
/// cash/upi/bank (wallet / adjust-next skip this dialog).
/// </summary>
public partial class RefundAccountDialog : Window
{
    private readonly ICashBankService? _cashBankService;
    private readonly string? _storeId;
    private readonly Func<string?, Task<LookupResult<List<Account>>>>? _accountLoader;
    private List<Account> _accounts = new();

    public RefundAccountResult? Result { get; private set; }

    private static readonly string[] Methods =
        { RefundMethods.Cash, RefundMethods.Upi, RefundMethods.Bank, RefundMethods.Credit };

    private static readonly Regex MobilePattern = new(@"^[6-9]\d{9}$", RegexOptions.Compiled);
    // Same rule as the server: "Walk-in", "walkin", "Walk in" are not a customer.
    private static readonly Regex WalkInPattern = new(@"^walk-?\s?in$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static bool IsWalkIn(string? name) => WalkInPattern.IsMatch(name?.Trim() ?? string.Empty);
    private const string RefundHint = "Posts an OUT movement (money leaving the drawer / bank) tagged to this sale return.";

    public RefundAccountDialog(decimal amount, ICashBankService? cashBankService = null, string? storeId = null,
        string? customerName = null, string? customerMobile = null,
        Func<string?, Task<LookupResult<List<Account>>>>? accountLoader = null)
    {
        InitializeComponent();
        _cashBankService = cashBankService;
        _storeId         = storeId;
        _accountLoader   = accountLoader;

        // Pre-fill the credit customer from the bill (walk-in bills start blank).
        NameBox.Text   = IsWalkIn(customerName) ? string.Empty : customerName?.Trim() ?? string.Empty;
        MobileBox.Text = customerMobile?.Trim() ?? string.Empty;

        AmountText.Text        = $"Rs. {amount:N2}";
        MethodCombo.ItemsSource = Methods;
        MethodCombo.SelectedIndex = 0;

        Loaded += async (_, _) => await LoadAccountsAsync();
    }

    private async Task LoadAccountsAsync()
    {
        if (_cashBankService == null && _accountLoader == null) { HintText.Text = "No account list — server will auto-route by tender."; return; }
        try
        {
            // Sale Return passes the offline billing cache loader; otherwise go live.
            var accounts = _accountLoader != null
                ? (await _accountLoader(_storeId)).Value
                : await _cashBankService!.GetAccountsAsync(_storeId);
            _accounts = accounts.Where(a => a.IsActive).ToList();
            // A store pays refunds out of its OWN drawer / bank (or one shared with it) - not other head-office
            // money. (Falls back to the full list only if the store has no such account.)
            if (!string.IsNullOrWhiteSpace(_storeId))
            {
                var own = _accounts.Where(a => a.IsUsableByStore(_storeId)).ToList();
                if (own.Count > 0) _accounts = own;
            }
            ApplyMethodFilter();
        }
        catch
        {
            HintText.Text = "Could not load accounts — server will auto-route by tender.";
        }
    }

    private bool IsCreditSelected => (MethodCombo.SelectedItem as string) == RefundMethods.Credit;

    private void MethodCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ApplyCreditMode();
        ApplyMethodFilter();
    }

    /// <summary>Credit keeps the money with the store: hide the account, ask who the credit belongs to.</summary>
    private void ApplyCreditMode()
    {
        bool credit = IsCreditSelected;
        var accountVis = credit ? Visibility.Collapsed : Visibility.Visible;
        var customerVis = credit ? Visibility.Visible : Visibility.Collapsed;
        AccountLabel.Visibility = AccountCombo.Visibility = accountVis;
        MobileLabel.Visibility = MobileBox.Visibility = NameLabel.Visibility = NameBox.Visibility = customerVis;
        if (credit)
        {
            HintText.Text = "No cash is paid out. The amount is kept as store credit on this customer's mobile number.";
            Dispatcher.BeginInvoke(() => (string.IsNullOrWhiteSpace(MobileBox.Text) ? MobileBox : NameBox).Focus());
        }
        else
        {
            HintText.Text = RefundHint;
        }
    }

    private void MobileBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        => e.Handled = !e.Text.All(char.IsDigit);

    private void ApplyMethodFilter()
    {
        if (_accounts.Count == 0 || IsCreditSelected) return;
        string method = MethodCombo.SelectedItem as string ?? "cash";
        bool wantCash = method == "cash";
        var filtered = _accounts.Where(a => a.IsCash == wantCash).ToList();
        if (filtered.Count == 0) filtered = _accounts;

        AccountCombo.ItemsSource = filtered;

        var (lastCashId, lastBankId) = DepositAccountPreferenceStore.Get(_storeId);
        string? preferred = wantCash ? lastCashId : lastBankId;
        // Same rule as Payment & Save: remembered account only while in this store's
        // scope (never another store's drawer), then the store's own, then first.
        AccountCombo.SelectedItem = DepositAccountSelector.Pick(filtered, preferred, _storeId) ?? filtered[0];

        HintText.Text = RefundHint;
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (IsCreditSelected) { ConfirmCredit(); return; }

        string method = MethodCombo.SelectedItem as string ?? "cash";
        var account = AccountCombo.SelectedItem as Account;

        DepositAccountPreferenceStore.Remember(
            _storeId,
            method == "cash" ? account?.Id : null,
            method != "cash" ? account?.Id : null);

        Result = new RefundAccountResult
        {
            Method      = method,
            AccountId   = account?.Id,
            AccountName = account?.Name ?? method.ToUpperInvariant(),
        };
        DialogResult = true;
        Close();
    }

    private void ConfirmCredit()
    {
        string mobile = MobileBox.Text.Trim();
        string name   = NameBox.Text.Trim();
        if (!MobilePattern.IsMatch(mobile))
        {
            DialogService.Warning("Enter the customer's 10-digit mobile number for store credit.", "Store Credit");
            MobileBox.Focus();
            return;
        }
        if (string.IsNullOrWhiteSpace(name) || IsWalkIn(name))
        {
            DialogService.Warning("Enter the customer name for store credit.", "Store Credit");
            NameBox.Focus();
            return;
        }

        Result = new RefundAccountResult
        {
            Method         = RefundMethods.Credit,
            AccountName    = "Store Credit",
            CustomerName   = name,
            CustomerMobile = mobile,
        };
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)     { Cancel_Click(this, new RoutedEventArgs()); e.Handled = true; }
        // Enter inside an open Tender dropdown commits the highlighted item — not the dialog.
        else if (e.Key == Key.Enter && !MethodCombo.IsDropDownOpen && !AccountCombo.IsDropDownOpen)
        { Ok_Click(this, new RoutedEventArgs()); e.Handled = true; }
        base.OnPreviewKeyDown(e);
    }
}
