using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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
    private List<Account> _accounts = new();

    public RefundAccountResult? Result { get; private set; }

    private static readonly string[] Methods = { "cash", "upi", "bank" };

    public RefundAccountDialog(decimal amount, ICashBankService? cashBankService = null, string? storeId = null)
    {
        InitializeComponent();
        _cashBankService = cashBankService;
        _storeId         = storeId;

        AmountText.Text        = $"Rs. {amount:N2}";
        MethodCombo.ItemsSource = Methods;
        MethodCombo.SelectedIndex = 0;

        Loaded += async (_, _) => await LoadAccountsAsync();
    }

    private async Task LoadAccountsAsync()
    {
        if (_cashBankService == null) { HintText.Text = "No account list — server will auto-route by tender."; return; }
        try
        {
            var accounts = await _cashBankService.GetAccountsAsync(_storeId);
            _accounts = accounts.Where(a => a.IsActive).ToList();
            // A store pays refunds out of its OWN drawer / bank - not head-office money.
            // (Falls back to the full list only if the store has no account of its own.)
            if (!string.IsNullOrWhiteSpace(_storeId))
            {
                var own = _accounts.Where(a => a.ScopeStoreId == _storeId).ToList();
                if (own.Count > 0) _accounts = own;
            }
            ApplyMethodFilter();
        }
        catch
        {
            HintText.Text = "Could not load accounts — server will auto-route by tender.";
        }
    }

    private void MethodCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => ApplyMethodFilter();

    private void ApplyMethodFilter()
    {
        if (_accounts.Count == 0) return;
        string method = MethodCombo.SelectedItem as string ?? "cash";
        bool wantCash = method == "cash";
        var filtered = _accounts.Where(a => a.IsCash == wantCash).ToList();
        if (filtered.Count == 0) filtered = _accounts;

        AccountCombo.ItemsSource = filtered;

        var (lastCashId, lastBankId) = DepositAccountPreferenceStore.Get(_storeId);
        string? preferred = wantCash ? lastCashId : lastBankId;
        AccountCombo.SelectedItem =
            (preferred != null ? filtered.FirstOrDefault(a => a.Id == preferred) : null) ?? filtered[0];

        HintText.Text = "Posts an OUT movement (money leaving the drawer / bank) tagged to this sale return.";
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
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

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)     { Cancel_Click(this, new RoutedEventArgs()); e.Handled = true; }
        else if (e.Key == Key.Enter) { Ok_Click(this, new RoutedEventArgs());     e.Handled = true; }
        base.OnPreviewKeyDown(e);
    }
}
