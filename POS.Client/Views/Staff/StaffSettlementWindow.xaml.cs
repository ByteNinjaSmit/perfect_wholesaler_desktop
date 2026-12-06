using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Staff;

/// <summary>
/// Settle a staff member's unpaid salary: by cash / bank / UPI / cheque from a Cash &amp; Bank account of
/// their scope, or in goods against a sale invoice. Goods above the payable become staff credit.
/// </summary>
public partial class StaffSettlementWindow : Window
{
    private readonly IStaffSettlementService _service;
    private readonly ICashBankService _cashBank;
    private readonly StaffBalance _staff;
    private List<Account> _payAccounts = new();
    // Receive mode: the staff pays back their credit (money in); otherwise we settle their payable.
    private readonly bool _receiveMode;

    public StaffSettlementWindow(IStaffSettlementService service, ICashBankService cashBank, StaffBalance staff,
        bool receiveMode = false)
    {
        InitializeComponent();
        _service = service;
        _cashBank = cashBank;
        _staff = staff;
        _receiveMode = receiveMode;

        Title = receiveMode ? StaffSettlementConstants.ReceiveTitle : StaffSettlementConstants.PayTitle;
        StaffNameText.Text = $"{staff.Name}  •  {staff.StaffCode}  •  {staff.StoreDisplay}";
        PayableText.Text = $"Payable (we owe): ₹ {staff.Payable:N2}";
        CreditText.Text = staff.HasCredit ? $"Credit (staff owes us): ₹ {staff.Credit:N2}" : string.Empty;

        DatePick.SelectedDate = POS.Client.Helpers.IstDateTime.Today;
        if (receiveMode)
        {
            HeaderTitleText.Text = "↩  Receive Staff Credit";
            PayFromLabel.Text = "Deposit To (Cash & Bank) *";
            SaveBtn.Content = "Record Receipt";
            TypeCombo.ItemsSource = StaffSettlementConstants.ReceiveTypeOptions;
            TypeCombo.SelectedIndex = 0;
            AmountBox.Text = staff.Credit.ToString("0.##", CultureInfo.InvariantCulture);
        }
        else
        {
            TypeCombo.ItemsSource = StaffSettlementConstants.TypeOptions;
            TypeCombo.SelectedIndex = staff.HasPayable ? 0 : StaffSettlementConstants.TypeOptions.Count - 1;
            AmountBox.Text = staff.HasPayable ? staff.Payable.ToString("0.##", CultureInfo.InvariantCulture) : string.Empty;
        }

        Loaded += async (_, _) => await LoadAccountsAsync();
    }

    private async Task LoadAccountsAsync()
    {
        try { _payAccounts = await _cashBank.GetAccountsAsync(_staff.StoreId); }
        catch { _payAccounts = new List<Account>(); }
        AccountCombo.ItemsSource = _payAccounts;
        ApplyType();
    }

    private string CurrentType() =>
        (TypeCombo.SelectedItem as StaffSettlementConstants.TypeOption)?.Value ?? StaffSettlementConstants.TypeCash;

    private void TypeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => ApplyType();

    private void ApplyType()
    {
        if (ExchangePanel == null || PayFromPanel == null) return;
        var type = CurrentType();
        var isExchange = type == StaffSettlementConstants.TypeExchange;
        ExchangePanel.Visibility = isExchange ? Visibility.Visible : Visibility.Collapsed;
        PayFromPanel.Visibility = isExchange ? Visibility.Collapsed : Visibility.Visible;

        if (!isExchange)
        {
            var wantType = type switch
            {
                StaffSettlementConstants.TypeCash => CashEnums.AccountCash,
                StaffSettlementConstants.TypeUpi => CashEnums.AccountUpi,
                _ => CashEnums.AccountBank,
            };
            var match = _payAccounts.FirstOrDefault(a => a.Type == wantType) ?? _payAccounts.FirstOrDefault();
            AccountCombo.SelectedItem = match;
            NoAccountsHint.Visibility = match == null ? Visibility.Visible : Visibility.Collapsed;
        }
        UpdateSplitHint();
    }

    private void AmountBox_TextChanged(object sender, TextChangedEventArgs e) => UpdateSplitHint();

    private bool TryAmount(out decimal amount) =>
        decimal.TryParse(AmountBox.Text, NumberStyles.Number, CultureInfo.InvariantCulture, out amount)
        || decimal.TryParse(AmountBox.Text, out amount);

    // Live explanation of where the money / goods value goes.
    private void UpdateSplitHint()
    {
        if (SplitHint == null) return;
        if (!TryAmount(out var amount) || amount <= 0) { SplitHint.Text = string.Empty; return; }
        if (_receiveMode)
        {
            var over = amount > _staff.Credit + StaffSettlementConstants.MoneyEpsilon;
            SplitHint.Foreground = over ? System.Windows.Media.Brushes.Firebrick : System.Windows.Media.Brushes.SeaGreen;
            SplitHint.Text = over
                ? $"Amount is more than the credit (₹ {_staff.Credit:N2})."
                : $"₹ {amount:N2} received; ₹ {_staff.Credit - amount:N2} credit stays with the staff.";
            return;
        }
        var isExchange = CurrentType() == StaffSettlementConstants.TypeExchange;
        var cleared = Math.Min(amount, _staff.Payable);
        var excess = Math.Max(0, amount - _staff.Payable);
        SplitHint.Foreground = excess > 0 && !isExchange
            ? System.Windows.Media.Brushes.Firebrick : System.Windows.Media.Brushes.SeaGreen;
        if (isExchange)
            SplitHint.Text = excess > 0
                ? $"₹ {cleared:N2} clears the payable, ₹ {excess:N2} becomes staff credit."
                : $"₹ {cleared:N2} clears part of the payable (₹ {_staff.Payable - cleared:N2} stays payable).";
        else
            SplitHint.Text = excess > 0
                ? $"Amount is more than the payable (₹ {_staff.Payable:N2}). Give extra money as a Cash Advance."
                : $"₹ {cleared:N2} paid; ₹ {_staff.Payable - cleared:N2} stays payable.";
    }

    private static string? Trim(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    // Picking the invoice fills the amount with its free goods value.
    private async void InvoiceNoBox_LostFocus(object sender, RoutedEventArgs e)
    {
        var no = InvoiceNoBox.Text?.Trim();
        if (string.IsNullOrEmpty(no)) return;
        try
        {
            var inv = await _service.PreviewInvoiceAsync(_staff.StaffId, no);
            if (inv == null) return;
            AmountBox.Text = inv.Available.ToString("0.##", CultureInfo.InvariantCulture);
            InvoiceHint.Text = inv.Available <= 0
                ? $"Invoice {inv.BillNo} (₹ {inv.InvoiceTotal:N2}) is already fully settled."
                : $"Invoice {inv.BillNo}: ₹ {inv.InvoiceTotal:N2}, ₹ {inv.Available:N2} unsettled.";
        }
        catch (Exception ex)
        {
            InvoiceHint.Text = ex.Message;
        }
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (DatePick.SelectedDate == null) { DialogService.Warning("Please choose a date.", "Settlement"); return; }
        if (!TryAmount(out var amount) || amount <= 0)
        {
            DialogService.Warning("Enter a valid amount greater than zero.", "Settlement");
            return;
        }
        var type = CurrentType();
        var isExchange = type == StaffSettlementConstants.TypeExchange;

        if (_receiveMode)
        {
            if (!_staff.HasCredit) { DialogService.Info(StaffSettlementConstants.NoCredit, "Receive Credit"); return; }
            if (amount > _staff.Credit + StaffSettlementConstants.MoneyEpsilon)
            {
                DialogService.Warning($"Amount cannot exceed the credit ₹ {_staff.Credit:N2}.", "Receive Credit");
                return;
            }
        }
        else if (!isExchange)
        {
            if (!_staff.HasPayable)
            {
                DialogService.Info(StaffSettlementConstants.NoPayable, "Settlement");
                return;
            }
            if (amount > _staff.Payable + StaffSettlementConstants.MoneyEpsilon)
            {
                DialogService.Warning($"Amount cannot exceed the payable ₹ {_staff.Payable:N2}. Use Cash Advance to give extra money.", "Settlement");
                return;
            }
        }
        else if (string.IsNullOrWhiteSpace(InvoiceNoBox.Text))
        {
            DialogService.Warning("Goods settlement needs the sale invoice number.", "Settlement");
            return;
        }

        var payAccount = isExchange ? null : AccountCombo.SelectedItem as Account;
        SaveBtn.IsEnabled = false;
        try
        {
            var request = new CreateStaffSettlementRequest
            {
                StaffId = _staff.StaffId,
                Type = type,
                Amount = amount,
                Date = DatePick.SelectedDate.Value.ToString("yyyy-MM-dd"),
                CashBankAccountId = Trim(payAccount?.Id ?? string.Empty),
                SaleInvoiceNo = isExchange ? Trim(InvoiceNoBox.Text) : null,
                Reference = Trim(ReferenceBox.Text),
                Note = Trim(NoteBox.Text),
            };
            var resp = _receiveMode ? await _service.ReceiveAsync(request) : await _service.CreateAsync(request);
            if (!resp.Success)
            {
                DialogService.Error(resp.Message, "Settlement");
                SaveBtn.IsEnabled = true;
                return;
            }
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
