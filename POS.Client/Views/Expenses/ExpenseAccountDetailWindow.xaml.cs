using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Expenses;

/// <summary>
/// Account ledger: running totals + expense entries + immutable settlement
/// history. Supports adding entries and recording settlements inline.
/// </summary>
public partial class ExpenseAccountDetailWindow : Window
{
    private readonly IExpenseService _expenses;
    private readonly ICashBankService _cashBank;
    private ExpenseAccount _account;
    private readonly bool _canCreate;
    private readonly bool _canDelete;

    public ExpenseAccountDetailWindow(IExpenseService expenses, ICashBankService cashBank,
        ExpenseAccount account, bool canCreate, bool canDelete)
    {
        InitializeComponent();
        _expenses = expenses;
        _cashBank = cashBank;
        _account = account;
        _canCreate = canCreate;
        _canDelete = canDelete;

        AddEntryBtn.Visibility = canCreate ? Visibility.Visible : Visibility.Collapsed;
        SettleBtn.Visibility = canCreate ? Visibility.Visible : Visibility.Collapsed;

        BindHeader();
        Loaded += async (_, _) => await LoadAsync();
    }

    private void BindHeader()
    {
        Title = $"Expense Account — {_account.Name}";
        AccountTitle.Text = _account.Name;
        AccountMeta.Text = $"{_account.Category}  •  {_account.ScopeLabel}";
        KpiExpense.Text = $"₹ {_account.TotalExpense:N2}";
        KpiPaid.Text = $"₹ {_account.TotalPaid:N2}";
        // Credit shows as a negative balance: the vendor owes us (reduces future expenses or can be refunded).
        KpiBalanceLabel.Text = _account.HasCredit ? "BALANCE (VENDOR OWES US)" : "OUTSTANDING";
        KpiOutstanding.Text = _account.BalanceDisplay;
        try { KpiOutstanding.Foreground = (Brush)new BrushConverter().ConvertFromString(_account.BalanceColor)!; }
        catch { /* keep default */ }
        KpiAdvance.Text     = $"₹ {_account.AdvanceBalance:N2}";
        KpiContact.Text = _account.ContactDisplay;
        StatusText.Text = _account.StatusLabel;
        try { StatusBadge.Background = (Brush)new BrushConverter().ConvertFromString(_account.StatusColor)!; }
        catch { /* keep default */ }
        // Settling only makes sense while something is outstanding.
        SettleBtn.IsEnabled = _canCreate && _account.CurrentOutstanding > 0;
        // A refund only makes sense while the vendor holds credit of ours.
        RefundBtn.Visibility = _canCreate && _account.HasCredit ? Visibility.Visible : Visibility.Collapsed;
    }

    private async Task LoadAsync()
    {
        try
        {
            // Refresh the account totals (they change as entries/settlements are added).
            var fresh = await _expenses.GetAccountAsync(_account.Id);
            if (fresh != null) { _account = fresh; BindHeader(); }

            var entries = await _expenses.GetEntriesAsync(_account.Id);
            EntriesGrid.ItemsSource = entries.Data;

            var settlements = await _expenses.GetSettlementsAsync(_account.Id);
            SettlementsGrid.ItemsSource = settlements.Data;
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "Expense Account");
        }
    }

    private async void AddEntry_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new ExpenseEntryWindow(_expenses, _account) { Owner = this };
        if (dlg.ShowDialog() == true) await LoadAsync();
    }

    private async void Settle_Click(object sender, RoutedEventArgs e)
    {
        if (_account.CurrentOutstanding <= 0)
        {
            DialogService.Info("This account has no outstanding balance to settle.", "Settlement");
            return;
        }
        var dlg = new SettlementWindow(_expenses, _cashBank, _account) { Owner = this };
        if (dlg.ShowDialog() == true) await LoadAsync();
    }

    private async void Refund_Click(object sender, RoutedEventArgs e)
    {
        if (!_account.HasCredit)
        {
            DialogService.Info("This account has no vendor credit to receive back.", "Refund");
            return;
        }
        var dlg = new SettlementWindow(_expenses, _cashBank, _account, refundMode: true) { Owner = this };
        if (dlg.ShowDialog() == true) await LoadAsync();
    }

    private async void DeleteEntry_Click(object sender, RoutedEventArgs e)
    {
        if (!_canDelete) { DialogService.Warning("You don't have permission.", "Access Denied"); return; }
        if (sender is not FrameworkElement { Tag: ExpenseEntry entry }) return;
        if (entry.PaidAmount > 0)
        {
            DialogService.Warning("This entry has settlements applied and cannot be deleted.", "Expense Entry");
            return;
        }
        if (!DialogService.Confirm($"Delete entry {entry.EntryNo} of ₹ {entry.Amount:N2}?", "Confirm")) return;
        try
        {
            await _expenses.DeleteEntryAsync(entry.Id);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "Expense Entry");
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
