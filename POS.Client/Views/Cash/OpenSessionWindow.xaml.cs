using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Cash;

/// <summary>
/// Open a daily cash session: choose the Cash &amp; Bank account it reconciles
/// against, count the opening drawer, and cross-check the count against that
/// account's book balance before opening.
/// </summary>
public partial class OpenSessionWindow : Window
{
    private readonly ICashSessionService _sessions;
    private readonly ICashBankService _accounts;
    private readonly string? _storeId;

    private List<Account> _cashAccounts = new();

    public OpenSessionWindow(ICashSessionService sessions, ICashBankService accounts, string? storeId)
    {
        InitializeComponent();
        _sessions = sessions;
        _accounts = accounts;
        _storeId = storeId;
        Denom.TotalChanged += UpdateDelta;
        Loaded += async (_, _) => await LoadAccountsAsync();
    }

    private async Task LoadAccountsAsync()
    {
        try
        {
            var all = await _accounts.GetAccountsAsync(_storeId);
            // A store session must tally the store's OWN drawer (the server rejects shared
            // accounts); only a central session may use a business-level cash account.
            _cashAccounts = all
                .Where(a => a.IsCash && (string.IsNullOrEmpty(_storeId)
                    ? string.IsNullOrEmpty(a.ScopeStoreId)
                    : a.ScopeStoreId == _storeId))
                .ToList();
            AccountCombo.ItemsSource = _cashAccounts;

            // Default to the store's auto-managed system drawer, else the first cash account.
            // The real drawer is the account that actually holds the cash; an empty
            // auto-created "Cash in Hand" must not win just because it is a system row.
            // Accounts owned by the selected store always win over shared (business-level / warehouse)
            // cash accounts that the server also returns for a store scope.
            var preferred = _cashAccounts
                .OrderByDescending(a => !string.IsNullOrEmpty(_storeId) && a.ScopeStoreId == _storeId)
                .ThenByDescending(a => a.CurrentBalance)
                .ThenByDescending(a => a.IsSystem)
                .FirstOrDefault();
            AccountCombo.SelectedItem = preferred;
        }
        catch (Exception ex)
        {
            DialogService.Error($"Failed to load cash accounts: {ex.Message}", "Open Session");
        }
        UpdateDelta();
    }

    private Account? SelectedAccount => AccountCombo.SelectedItem as Account;

    private void AccountCombo_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        => UpdateDelta();

    // Live: book balance of the picked account and how the counted drawer compares.
    private void UpdateDelta()
    {
        var book = SelectedAccount?.CurrentBalance ?? 0m;
        BookBalanceText.Text = $"₹ {book:N2}";

        var delta = Denom.Total() - book;
        DeltaText.Text = $"₹ {delta:N2}";

        var tallied = delta == 0m;
        var brush = tallied ? "#1B7A33" : (delta > 0m ? "#1565C0" : "#C62828");
        DeltaText.Foreground = (Brush)new BrushConverter().ConvertFromString(brush)!;
        DeltaBorder.Background = (Brush)new BrushConverter().ConvertFromString(tallied ? "#F1F8F2" : "#FFF4F4")!;
        // The session closes only when cash tallies, so syncing the books to the count is the
        // default. Set it when the box appears, so the user can still untick it.
        if (!tallied && SyncCheck.Visibility != Visibility.Visible) SyncCheck.IsChecked = true;
        SyncCheck.Visibility = tallied ? Visibility.Collapsed : Visibility.Visible;
        if (tallied) SyncCheck.IsChecked = false;
    }

    private async void Open_Click(object sender, RoutedEventArgs e)
    {
        var book = SelectedAccount?.CurrentBalance ?? 0m;
        var counted = Denom.Total();
        var delta = counted - book;

        // Opening with an empty count while the books hold cash creates a false variance
        // (and a wrong opening balance) — make the user confirm it explicitly.
        bool? acknowledgeVariance = null;
        if (counted <= 0m && book > 0m)
        {
            var proceed = DialogService.Confirm(
                $"Counted cash is ₹0.00 but the book balance is ₹{book:N2}.\n\n" +
                "Opening the session like this will record a variance of the full amount. " +
                "Count the drawer first, or confirm to open anyway.\n\nOpen with ₹0.00 counted?",
                "Open Session - Variance");
            if (!proceed) return;
            acknowledgeVariance = true;
        }

        var req = new OpenSessionRequest
        {
            StoreId = _storeId,
            AccountId = SelectedAccount?.Id,
            OpeningDenomination = Denom.GetPayload(),
            SyncOpeningBalance = delta != 0m && SyncCheck.IsChecked == true,
            Notes = string.IsNullOrWhiteSpace(NotesBox.Text) ? null : NotesBox.Text.Trim(),
            AcknowledgeVariance = acknowledgeVariance,
        };

        OpenBtn.IsEnabled = false;
        try
        {
            try
            {
                await _sessions.OpenAsync(req);
            }
            catch (ApiException ex) when (ex.Code == CashEnums.OpeningVarianceCode && req.AcknowledgeVariance != true)
            {
                // Server compared the count with the book balance and wants an explicit OK.
                var serverBook = ex.DetailNumber("bookBalance") ?? book;
                var diff = counted - serverBook;
                var proceed = DialogService.Confirm(
                    $"Counted cash ₹{counted:N2} differs from the book balance ₹{serverBook:N2} " +
                    $"({(diff > 0 ? "excess" : "short")} ₹{Math.Abs(diff):N2}).\n\n" +
                    "Open the session with this variance?",
                    "Open Session - Variance");
                if (!proceed)
                {
                    OpenBtn.IsEnabled = true;
                    return;
                }
                req.AcknowledgeVariance = true;
                await _sessions.OpenAsync(req);
            }
            DialogResult = true;
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "Open Session");
            OpenBtn.IsEnabled = true;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
