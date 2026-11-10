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

    // Cash & Bank accounts available for this expense account's scope.
    private List<Account> _payAccounts = new();

    public SettlementWindow(IExpenseService expenses, ICashBankService cashBank, ExpenseAccount account)
    {
        InitializeComponent();
        _expenses = expenses;
        _cashBank = cashBank;
        _account = account;
        _outstanding = account.CurrentOutstanding;

        AccountName.Text = $"{account.Name}  •  {account.Category}";
        OutstandingText.Text = $"Outstanding: ₹ {_outstanding:N2}";

        TypeCombo.ItemsSource = ExpenseEnums.SettlementTypeOptions;
        TypeCombo.SelectedIndex = 0;
        DatePick.SelectedDate = DateTime.Today;
        AmountBox.Text = _outstanding.ToString("0.##");

        Loaded += async (_, _) => await LoadAccountsAsync();
    }

    // Load the scope-wise Cash & Bank accounts (store drawer + business-level).
    private async Task LoadAccountsAsync()
    {
        try
        {
            _payAccounts = await _cashBank.GetAccountsAsync(_account.ScopeStoreId);
        }
        catch
        {
            _payAccounts = new List<Account>();
        }
        AccountCombo.ItemsSource = _payAccounts;
        ApplyType();
    }

    private string CurrentType() =>
        (TypeCombo.SelectedItem as ExpenseEnums.Option)?.Value ?? ExpenseEnums.SettlementCash;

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

        // cash → cash drawer; upi → upi; bank/cheque → bank account.
        var wantType = type switch
        {
            ExpenseEnums.SettlementCash => CashEnums.AccountCash,
            ExpenseEnums.SettlementUpi => CashEnums.AccountUpi,
            _ => CashEnums.AccountBank,
        };
        var match = _payAccounts.FirstOrDefault(a => a.Type == wantType)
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
            DialogService.Warning($"Amount cannot exceed the outstanding ₹ {_outstanding:N2}.", "Settlement");
            return;
        }
        if (type == ExpenseEnums.SettlementExchange && string.IsNullOrWhiteSpace(InvoiceNoBox.Text))
        {
            DialogService.Warning("Exchange settlement needs a sale invoice number.", "Settlement");
            return;
        }

        var isMonetary = type != ExpenseEnums.SettlementExchange;
        var payAccount = AccountCombo.SelectedItem as Account;

        SaveBtn.IsEnabled = false;
        try
        {
            var req = new CreateSettlementRequest
            {
                Type = type,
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

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
