using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Cash;

/// <summary>Add / edit a Cash &amp; Bank account. Type is fixed once created.</summary>
public partial class AccountWindow : Window
{
    private readonly ICashBankService _cashBank;
    private readonly IStoreService _storeService;
    private readonly bool _isSuperAdmin;
    private readonly string? _scopedStoreId;
    private readonly Account? _existing;

    public AccountWindow(
        ICashBankService cashBank,
        IStoreService storeService,
        bool isSuperAdmin,
        string? scopedStoreId,
        Account? existing)
    {
        InitializeComponent();
        _cashBank = cashBank;
        _storeService = storeService;
        _isSuperAdmin = isSuperAdmin;
        _scopedStoreId = scopedStoreId;
        _existing = existing;

        TypeCombo.ItemsSource = CashEnums.AccountTypeOptions;
        TypeCombo.SelectedIndex = 0;
        StorePanel.Visibility = isSuperAdmin ? Visibility.Visible : Visibility.Collapsed;

        Loaded += async (_, _) => await InitAsync();
    }

    private async Task InitAsync()
    {
        if (_isSuperAdmin)
        {
            var items = new List<Store> { new() { Id = string.Empty, Name = "All Stores (Business-level)" } };
            try { items.AddRange(await _storeService.GetAllAsync()); }
            catch { /* leave just the business-level option */ }
            StoreCombo.ItemsSource = items;
            StoreCombo.SelectedItem =
                items.FirstOrDefault(s => s.Id == (_existing?.ScopeStoreId ?? _scopedStoreId)) ?? items[0];
        }

        if (_existing != null)
        {
            HeaderText.Text = "🏦  Edit Account";
            Title = "Edit Account";
            TypeCombo.SelectedItem = CashEnums.AccountTypeOptions.FirstOrDefault(o => o.Value == _existing.Type);
            TypeCombo.IsEnabled = false;
            NameBox.Text = _existing.Name;
            HolderBox.Text = _existing.AccountHolderName;
            BankNameBox.Text = _existing.BankName;
            BranchBox.Text = _existing.BranchName;
            AcctNoBox.Text = _existing.AccountNumber;
            IfscBox.Text = _existing.Ifsc;
            UpiBox.Text = _existing.UpiId;
            NotesBox.Text = _existing.Notes;
            OpeningPanel.Visibility = Visibility.Collapsed; // opening balance is create-only
        }
        ApplyTypeVisibility();
    }

    private void TypeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => ApplyTypeVisibility();

    private string CurrentType() => (TypeCombo.SelectedItem as CashEnums.Option)?.Value ?? CashEnums.AccountBank;

    private void ApplyTypeVisibility()
    {
        if (BankPanel == null || UpiPanel == null) return;
        var type = CurrentType();
        BankPanel.Visibility = type == CashEnums.AccountBank ? Visibility.Visible : Visibility.Collapsed;
        UpiPanel.Visibility = type == CashEnums.AccountUpi ? Visibility.Visible : Visibility.Collapsed;
    }

    private string? SelectedStoreId()
    {
        if (!_isSuperAdmin) return _scopedStoreId;
        var id = (StoreCombo.SelectedItem as Store)?.Id;
        return string.IsNullOrEmpty(id) ? null : id;
    }

    private static string? Trim(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(NameBox.Text))
        {
            DialogService.Warning("Account name is required.", "Account");
            return;
        }
        var type = CurrentType();
        if (type == CashEnums.AccountBank && (string.IsNullOrWhiteSpace(AcctNoBox.Text) || string.IsNullOrWhiteSpace(IfscBox.Text)))
        {
            DialogService.Warning("Bank accounts need an account number and IFSC.", "Account");
            return;
        }
        if (type == CashEnums.AccountUpi && string.IsNullOrWhiteSpace(UpiBox.Text))
        {
            DialogService.Warning("UPI accounts need a UPI ID.", "Account");
            return;
        }

        SaveBtn.IsEnabled = false;
        try
        {
            if (_existing == null)
            {
                decimal.TryParse(OpeningBox.Text, out var opening);
                var req = new CreateAccountRequest
                {
                    Type = type,
                    Name = NameBox.Text.Trim(),
                    StoreId = SelectedStoreId(),
                    AccountHolderName = Trim(HolderBox.Text),
                    BankName = Trim(BankNameBox.Text),
                    BranchName = Trim(BranchBox.Text),
                    AccountNumber = Trim(AcctNoBox.Text),
                    Ifsc = Trim(IfscBox.Text),
                    UpiId = Trim(UpiBox.Text),
                    OpeningBalance = opening,
                    Notes = Trim(NotesBox.Text),
                };
                await _cashBank.CreateAccountAsync(req);
            }
            else
            {
                var req = new UpdateAccountRequest
                {
                    Name = NameBox.Text.Trim(),
                    StoreId = _existing.IsSystem ? null : SelectedStoreId(),
                    AccountHolderName = Trim(HolderBox.Text),
                    BankName = Trim(BankNameBox.Text),
                    BranchName = Trim(BranchBox.Text),
                    AccountNumber = Trim(AcctNoBox.Text),
                    Ifsc = Trim(IfscBox.Text),
                    UpiId = Trim(UpiBox.Text),
                    Notes = Trim(NotesBox.Text),
                };
                await _cashBank.UpdateAccountAsync(_existing.Id, req);
            }
            DialogResult = true;
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "Account");
            SaveBtn.IsEnabled = true;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
