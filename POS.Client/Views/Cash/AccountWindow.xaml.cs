using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;

namespace POS.Client.Views.Cash;

/// <summary>Add / edit a Cash &amp; Bank account. Type is fixed once created.</summary>
public partial class AccountWindow : Window
{
    private readonly ICashBankService _cashBank;
    private readonly IStoreService _storeService;
    private readonly IWarehouseService _warehouseService;
    private readonly bool _isSuperAdmin;
    private readonly string? _scopedStoreId;
    private readonly AccountOwnerOption? _filter;
    private readonly Account? _existing;
    private readonly AccountSharingViewModel _sharing;

    public AccountWindow(
        ICashBankService cashBank,
        IStoreService storeService,
        IWarehouseService warehouseService,
        bool isSuperAdmin,
        string? scopedStoreId,
        AccountOwnerOption? filter,
        Account? existing)
    {
        InitializeComponent();
        _cashBank = cashBank;
        _storeService = storeService;
        _warehouseService = warehouseService;
        _isSuperAdmin = isSuperAdmin;
        _scopedStoreId = scopedStoreId;
        _filter = filter;
        _existing = existing;
        _sharing = new AccountSharingViewModel(isSuperAdmin);
        SharePanel.DataContext = _sharing;
        ShareLabel.Text = CashEnums.SharingLabel;
        ShareHint.Text = CashEnums.SharingHint;
        DrawerPanel.DataContext = _sharing;
        DrawerText.Text = CashEnums.HeadOfficeDrawerLabel;
        DrawerHint.Text = CashEnums.HeadOfficeDrawerHint;

        TypeCombo.ItemsSource = CashEnums.AccountTypeOptions;
        TypeCombo.SelectedIndex = 0;
        OwnerPanel.Visibility = isSuperAdmin ? Visibility.Visible : Visibility.Collapsed;
        // Head office saves only once the owner list is there.
        SaveBtn.IsEnabled = !isSuperAdmin;

        Loaded += async (_, _) => await InitAsync();
    }

    private async Task InitAsync()
    {
        if (_isSuperAdmin)
        {
            var options = await AccountOwnerOptions.LoadAsync(_storeService, _warehouseService);
            var owner = AccountOwnerOptions.Select(
                options, _existing != null ? AccountOwnerOption.Of(_existing) : _filter);
            _sharing.Load(options, _existing);
            OwnerCombo.ItemsSource = options;
            OwnerCombo.SelectedItem = owner;
            // The system cash account never changes owner.
            OwnerCombo.IsEnabled = _existing?.IsSystem != true;
            SaveBtn.IsEnabled = true;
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
        ApplyOwner();
    }

    private void OwnerCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => ApplyOwner();

    // The owner and the type decide the hint and what sharing is offered.
    private void ApplyOwner()
    {
        if (_sharing == null || OwnerHint == null) return;
        var owner = OwnerCombo.SelectedItem as AccountOwnerOption;
        var kind = owner?.Kind;
        _sharing.Update(kind, CurrentType(), owner?.StoreId);

        // The sharing list carries its own hint.
        var headOfficeOnly = !_sharing.IsOffered && kind is AccountOwnerKind.Central or AccountOwnerKind.Warehouse;
        OwnerHint.Text = headOfficeOnly ? CashEnums.OwnerPrivacyHint : string.Empty;
        OwnerHint.Visibility = headOfficeOnly ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>A store user's account is always their store's.</summary>
    private AccountOwnerOption SelectedOwner() =>
        _isSuperAdmin
            ? (AccountOwnerOption)OwnerCombo.SelectedItem
            : AccountOwnerOption.ForStore(_scopedStoreId ?? string.Empty, string.Empty);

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
            var owner = SelectedOwner();
            if (_existing == null)
            {
                decimal.TryParse(OpeningBox.Text, out var opening);
                var req = new CreateAccountRequest
                {
                    Type = type,
                    Name = NameBox.Text.Trim(),
                    StoreId = owner.StoreId,
                    WarehouseId = owner.WarehouseId,
                    SharedStoreIds = _sharing.RequestValue(),
                    UsedByHeadOffice = _sharing.DrawerRequestValue(),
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
                    StoreId = owner.StoreId,
                    WarehouseId = owner.WarehouseId,
                    SharedStoreIds = _sharing.RequestValue(),
                    UsedByHeadOffice = _sharing.DrawerRequestValue(),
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
