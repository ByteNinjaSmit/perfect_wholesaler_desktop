using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Expenses;

/// <summary>
/// Record a settlement (payment) against an expense account. Monetary types post
/// to Cash &amp; Bank on the server against the chosen account; Exchange settles
/// against a sale invoice and moves no money.
/// </summary>
public partial class SettlementWindow : Window
{
    private readonly IExpenseService _expenses;
    private readonly ICashBankService _cashBank;
    private readonly ExpenseAccount _account;
    private readonly decimal _outstanding;
    // Refund mode: the vendor pays back its credit (money IN) instead of us paying an outstanding.
    private readonly bool _refundMode;

    // Cash & Bank accounts available for this expense account's scope.
    private List<Account> _payAccounts = new();

    public SettlementWindow(IExpenseService expenses, ICashBankService cashBank, ExpenseAccount account,
        bool refundMode = false, bool exchangeOnly = false)
    {
        InitializeComponent();
        _expenses = expenses;
        _cashBank = cashBank;
        _account = account;
        _refundMode = refundMode;
        _outstanding = refundMode ? account.AdvanceBalance : account.CurrentOutstanding;

        AccountName.Text = $"{account.Name}  •  {account.Category}";
        if (refundMode)
        {
            Title = "Receive Refund";
            HeaderTitle.Text = "↩  Receive Refund";
            OutstandingText.Text = $"Vendor credit: ₹ {_outstanding:N2} (they owe us)";
            TypeLabel.Text = "Received As *";
            PayFromLabel.Text = "Deposit To (Cash & Bank) *";
            SaveBtn.Content = "Record Refund";
            TypeCombo.ItemsSource = ExpenseEnums.RefundMethodOptions;
        }
        else if (exchangeOnly)
        {
            // Nothing is owed, so only goods can still be booked: the whole value becomes vendor credit.
            Title = "Exchange (Goods)";
            HeaderTitle.Text = "Exchange (Goods) — add vendor credit";
            OutstandingText.Text = "Nothing outstanding. Goods given now become vendor credit (they owe us).";
            TypeCombo.ItemsSource = ExpenseEnums.SettlementTypeOptions
                .Where(o => o.Value == ExpenseEnums.SettlementExchange).ToList();
        }
        else
        {
            OutstandingText.Text = $"Outstanding: ₹ {_outstanding:N2}";
            TypeCombo.ItemsSource = ExpenseEnums.SettlementTypeOptions;
        }
        TypeCombo.SelectedIndex = 0;
        DatePick.SelectedDate = POS.Client.Helpers.IstDateTime.Today;
        AmountBox.Text = _outstanding > 0 ? _outstanding.ToString("0.##") : string.Empty;

        Loaded += async (_, _) => await LoadAccountsAsync();
    }

    // Load the scope-wise Cash & Bank accounts (store drawer + business-level).
    private async Task LoadAccountsAsync()
    {
        try
        {
            // Only cash drawers and bank accounts can pay / receive an expense settlement.
            _payAccounts = (await _cashBank.GetAccountsAsync(_account.ScopeStoreId))
                .Where(a => a.Type == CashEnums.AccountCash || a.Type == CashEnums.AccountBank).ToList();
        }
        catch
        {
            _payAccounts = new List<Account>();
        }
        AccountCombo.ItemsSource = _payAccounts;
        ApplyType();
    }

    private string CurrentType() =>
        (TypeCombo.SelectedItem as ExpenseEnums.Option)?.Value ?? ExpenseEnums.SettlementCashBank;

    private void TypeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => ApplyType();

    // Toggle conditional panels + preselect the Cash & Bank account matching the type.
    private void ApplyType()
    {
        if (ExchangePanel == null || ChequePanel == null || PayFromPanel == null) return;
        var type = CurrentType();
        var isExchange = type == ExpenseEnums.SettlementExchange;

        ExchangePanel.Visibility = isExchange ? Visibility.Visible : Visibility.Collapsed;
        ChequePanel.Visibility = type == ExpenseEnums.SettlementCheque ? Visibility.Visible : Visibility.Collapsed;
        PayFromPanel.Visibility = isExchange ? Visibility.Collapsed : Visibility.Visible;

        if (isExchange) return;

        // Prefer the scope's cash drawer; the user can pick any cash / bank account.
        var match = _payAccounts.FirstOrDefault(a => a.Type == CashEnums.AccountCash)
                    ?? _payAccounts.FirstOrDefault();
        AccountCombo.SelectedItem = match;
        NoAccountsHint.Visibility = match == null ? Visibility.Visible : Visibility.Collapsed;
    }

    private static string? Trim(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (DatePick.SelectedDate == null)
        {
            DialogService.Warning("Please choose a date.", "Settlement");
            return;
        }
        if (!decimal.TryParse(AmountBox.Text, out var amount) || amount <= 0)
        {
            DialogService.Warning("Enter a valid amount greater than zero.", "Settlement");
            return;
        }
        var type = CurrentType();

        // Cash / bank / UPI / cheque can't exceed what is owed. Goods (exchange) can: the
        // excess becomes vendor advance, capped by the linked sale invoice on the server.
        if (type != ExpenseEnums.SettlementExchange && amount > _outstanding + 0.001m)
        {
            DialogService.Warning(_refundMode
                ? $"Refund cannot exceed the vendor credit ₹ {_outstanding:N2}."
                : $"Amount cannot exceed the outstanding ₹ {_outstanding:N2}.", "Settlement");
            return;
        }
        if (type == ExpenseEnums.SettlementExchange && string.IsNullOrWhiteSpace(InvoiceNoBox.Text))
        {
            DialogService.Warning("Exchange settlement needs a sale invoice number.", "Settlement");
            return;
        }

        var isMonetary = type != ExpenseEnums.SettlementExchange;
        var payAccount = AccountCombo.SelectedItem as Account;
        if (isMonetary && payAccount == null)
        {
            DialogService.Warning("Choose the Cash & Bank account to use.", "Settlement");
            return;
        }
        // The account decides how the settlement is recorded: cash drawer -> "cash", bank -> "bank".
        var moneyType = payAccount?.Type == CashEnums.AccountCash ? ExpenseEnums.SettlementCash : ExpenseEnums.SettlementBank;

        SaveBtn.IsEnabled = false;
        try
        {
            var req = new CreateSettlementRequest
            {
                Type = _refundMode ? ExpenseEnums.SettlementRefund : (isMonetary ? moneyType : type),
                RefundMethod = _refundMode ? moneyType : null,
                Amount = amount,
                Date = DatePick.SelectedDate.Value.ToString("yyyy-MM-dd"),
                Reference = Trim(ReferenceBox.Text),
                Note = Trim(NoteBox.Text),
                SaleInvoiceNo = type == ExpenseEnums.SettlementExchange ? Trim(InvoiceNoBox.Text) : null,
                ChequeNo = type == ExpenseEnums.SettlementCheque ? Trim(ChequeNoBox.Text) : null,
                ChequeDate = type == ExpenseEnums.SettlementCheque && ChequeDatePick.SelectedDate != null
                    ? ChequeDatePick.SelectedDate.Value.ToString("yyyy-MM-dd") : null,
                BankName = type == ExpenseEnums.SettlementCheque ? Trim(BankNameBox.Text) : null,
                // Pin the money movement to the chosen Cash & Bank account.
                CashBankAccountId = isMonetary ? Trim(payAccount?.Id ?? string.Empty) : null,
            };
            await _expenses.CreateSettlementAsync(_account.Id, req);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "Settlement");
            SaveBtn.IsEnabled = true;
        }
    }

    // Picking the invoice fills the amount with its unsettled goods value, so settling a ₹450 invoice
    // against a ₹200 payable records ₹450 — the ₹250 excess becomes vendor credit on the server.
    private async void InvoiceNoBox_LostFocus(object sender, RoutedEventArgs e)
    {
        var no = InvoiceNoBox.Text?.Trim();
        if (_refundMode || string.IsNullOrEmpty(no)) return;
        try
        {
            var inv = await _expenses.PreviewExchangeInvoiceAsync(_account.Id, no);
            if (inv == null) return;
            AmountBox.Text = inv.Available.ToString("0.##");
            var credit = Math.Max(0, inv.Available - _outstanding);
            InvoiceHint.Text = inv.Available <= 0
                ? $"Invoice {inv.BillNo} (₹ {inv.InvoiceTotal:N2}) is already fully settled."
                : $"Invoice {inv.BillNo}: ₹ {inv.InvoiceTotal:N2}, ₹ {inv.Available:N2} unsettled. " +
                  (credit > 0
                      ? $"₹ {Math.Min(inv.Available, _outstanding):N2} clears the dues, ₹ {credit:N2} becomes vendor credit."
                      : "Clears part of the dues.");
        }
        catch (Exception ex)
        {
            InvoiceHint.Text = ex.Message;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
