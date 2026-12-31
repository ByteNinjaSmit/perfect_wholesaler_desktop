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
/// Pay a staff member's salary due by cash / bank / UPI / cheque from a Cash &amp; Bank account of their
/// scope, or in goods against a sale invoice (goods above the due become an advance), or receive an
/// advance back.
/// </summary>
public partial class StaffSettlementWindow : Window
{
    private readonly IStaffSettlementService _service;
    private readonly ICashBankService _cashBank;
    private readonly StaffBalance _staff;
    private List<Account> _payAccounts = new();
    // Receive mode: the staff pays their advance back (money in); otherwise we pay their salary due.
    private readonly bool _receiveMode;

    public StaffSettlementWindow(IStaffSettlementService service, ICashBankService cashBank, StaffBalance staff,
        bool receiveMode = false, bool startWithGoods = false)
    {
        InitializeComponent();
        _service = service;
        _cashBank = cashBank;
        _staff = staff;
        _receiveMode = receiveMode;

        Title = receiveMode ? StaffSettlementConstants.ReceiveTitle : StaffSettlementConstants.PayTitle;
        StaffNameText.Text = $"{staff.Name}  •  {staff.StaffCode}  •  {staff.StoreDisplay}";
        PayableText.Text = $"Salary due: ₹ {staff.Payable:N2}";
        CreditText.Text = staff.HasCredit ? $"Advance: ₹ {staff.Credit:N2}" : string.Empty;

        DatePick.SelectedDate = POS.Client.Helpers.IstDateTime.Today;
        if (receiveMode)
        {
            HeaderTitleText.Text = "↩  Receive Back";
            PayFromLabel.Text = "Deposit To (Cash & Bank) *";
            SaveBtn.Content = "Record Receipt";
            TypeCombo.ItemsSource = StaffSettlementConstants.ReceiveTypeOptions;
            TypeCombo.SelectedIndex = 0;
            AmountBox.Text = staff.Credit.ToString("0.##", CultureInfo.InvariantCulture);
        }
        else
        {
            TypeCombo.ItemsSource = StaffSettlementConstants.TypeOptions;
            TypeCombo.SelectedIndex = staff.HasPayable && !startWithGoods ? 0 : StaffSettlementConstants.TypeOptions.Count - 1;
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
                ? $"Amount is more than the advance (₹ {_staff.Credit:N2})."
                : $"₹ {amount:N2} received; ₹ {_staff.Credit - amount:N2} advance stays.";
            return;
        }
        var isExchange = CurrentType() == StaffSettlementConstants.TypeExchange;
        var cleared = Math.Min(amount, _staff.Payable);
        var excess = Math.Max(0, amount - _staff.Payable);
        SplitHint.Foreground = excess > 0 && !isExchange
            ? System.Windows.Media.Brushes.Firebrick : System.Windows.Media.Brushes.SeaGreen;
        if (isExchange)
            SplitHint.Text = excess > 0
                ? $"₹ {cleared:N2} clears the salary due, ₹ {excess:N2} becomes an advance."
                : $"₹ {cleared:N2} clears part of the salary due (₹ {_staff.Payable - cleared:N2} stays due).";
        else
            SplitHint.Text = excess > 0
                ? $"Amount is more than the salary due (₹ {_staff.Payable:N2}). Use Give Advance for extra money."
                : $"₹ {cleared:N2} paid; ₹ {_staff.Payable - cleared:N2} stays due.";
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
        if (DatePick.SelectedDate == null) { DialogService.Warning("Please choose a date.", "Staff Payment"); return; }
        if (!TryAmount(out var amount) || amount <= 0)
        {
            DialogService.Warning("Enter a valid amount greater than zero.", "Staff Payment");
            return;
        }
        var type = CurrentType();
        var isExchange = type == StaffSettlementConstants.TypeExchange;

        if (_receiveMode)
        {
            if (!_staff.HasCredit) { DialogService.Info(StaffSettlementConstants.NoCredit, StaffSettlementConstants.ReceiveTitle); return; }
            if (amount > _staff.Credit + StaffSettlementConstants.MoneyEpsilon)
            {
                DialogService.Warning($"Amount cannot exceed the advance ₹ {_staff.Credit:N2}.", StaffSettlementConstants.ReceiveTitle);
                return;
            }
        }
        else if (!isExchange)
        {
            if (!_staff.HasPayable)
            {
                DialogService.Info(StaffSettlementConstants.NoPayable, "Staff Payment");
                return;
            }
            if (amount > _staff.Payable + StaffSettlementConstants.MoneyEpsilon)
            {
                DialogService.Warning($"Amount cannot exceed the salary due ₹ {_staff.Payable:N2}. Use Give Advance for extra money.", "Staff Payment");
                return;
            }
        }
        else if (string.IsNullOrWhiteSpace(InvoiceNoBox.Text))
        {
            DialogService.Warning("Paying with goods needs the sale invoice number.", "Staff Payment");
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
                DialogService.Error(resp.Message, "Staff Payment");
                SaveBtn.IsEnabled = true;
                return;
            }
            DialogResult = true;
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "Staff Payment");
            SaveBtn.IsEnabled = true;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
