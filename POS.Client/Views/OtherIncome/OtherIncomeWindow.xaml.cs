using System.Linq;
using System.Windows;
using System.Windows.Controls;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.OtherIncome;

/// <summary>
/// Record non-sale income. Super admin may pick a store (or leave it as head office);
/// store users are pinned to their own store. The deposit account combo lists the
/// accounts valid for the chosen store; "Auto" lets the server pick by payment mode.
/// </summary>
public partial class OtherIncomeWindow : Window
{
    private static readonly Account AutoAccount = new() { Id = string.Empty, Name = "Auto (by payment mode)" };
    private static readonly Store HeadOffice = new() { Id = string.Empty, Name = "Head Office" };

    private readonly IOtherIncomeService _income;
    private readonly IStoreService _stores;
    private readonly ICashBankService _cashBank;
    private readonly bool _isSuperAdmin;
    private readonly string? _preStore;

    public OtherIncomeWindow(
        IOtherIncomeService income, IStoreService stores, ICashBankService cashBank,
        bool isSuperAdmin, string? preStore)
    {
        InitializeComponent();
        _income = income;
        _stores = stores;
        _cashBank = cashBank;
        _isSuperAdmin = isSuperAdmin;
        _preStore = preStore;

        SourceCombo.ItemsSource = BusinessOpsEnums.IncomeSourceOptions;
        SourceCombo.SelectedIndex = 0;
        ModeCombo.ItemsSource = BusinessOpsEnums.IncomePaymentModeOptions;
        ModeCombo.SelectedIndex = 0;
        DatePick.SelectedDate = POS.Client.Helpers.IstDateTime.Today;
        DatePick.DisplayDateEnd = POS.Client.Helpers.IstDateTime.Today;

        if (_isSuperAdmin) StorePanel.Visibility = Visibility.Visible;
        Loaded += async (_, _) => await InitAsync();
    }

    private string? CurrentStoreId() =>
        _isSuperAdmin ? NullIfBlank((StoreCombo.SelectedItem as Store)?.Id) : _preStore;

    private async Task InitAsync()
    {
        try
        {
            if (_isSuperAdmin)
            {
                var stores = new List<Store> { HeadOffice };
                stores.AddRange(await _stores.GetAllAsync());
                StoreCombo.ItemsSource = stores;
                StoreCombo.SelectedItem = stores.FirstOrDefault(s => s.Id == (_preStore ?? string.Empty)) ?? HeadOffice;
            }
            else
            {
                await LoadAccountsAsync();
            }
        }
        catch (Exception ex) { DialogService.Error(ex.Message, "Add Other Income"); }
    }

    private async void StoreCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded && StoreCombo.SelectedItem == null) return;
        try { await LoadAccountsAsync(); }
        catch (Exception ex) { DialogService.Error(ex.Message, "Add Other Income"); }
    }

    private async Task LoadAccountsAsync()
    {
        var accounts = await _cashBank.GetAccountsAsync(CurrentStoreId());
        var list = new List<Account> { AutoAccount };
        list.AddRange(accounts);
        AccountCombo.ItemsSource = list;
        AccountCombo.SelectedIndex = 0;
    }

    private void SourceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var isOther = (SourceCombo.SelectedItem as BusinessOpsEnums.Option)?.Value == BusinessOpsEnums.IncomeSourceOther;
        CustomPanel.Visibility = isOther ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!decimal.TryParse(AmountBox.Text, out var amount) || amount <= 0)
        {
            DialogService.Warning("Enter an amount greater than 0.", "Add Other Income");
            return;
        }
        var source = (SourceCombo.SelectedItem as BusinessOpsEnums.Option)?.Value;
        if (string.IsNullOrEmpty(source))
        {
            DialogService.Warning("Choose the income source.", "Add Other Income");
            return;
        }
        var custom = NullIfBlank(CustomBox.Text);
        if (source == BusinessOpsEnums.IncomeSourceOther && custom == null)
        {
            DialogService.Warning("Describe the source when you choose \"Other\".", "Add Other Income");
            return;
        }

        var req = new CreateOtherIncomeRequest
        {
            StoreId = CurrentStoreId(),
            AccountId = NullIfBlank((AccountCombo.SelectedItem as Account)?.Id),
            Source = source,
            CustomSource = source == BusinessOpsEnums.IncomeSourceOther ? custom : null,
            Amount = amount,
            PaymentMode = (ModeCombo.SelectedItem as BusinessOpsEnums.Option)?.Value ?? "cash",
            // Keep the current time-of-day so same-day entries sort chronologically in the list.
            Date = DatePick.SelectedDate.HasValue
                ? (DatePick.SelectedDate.Value.Date + DateTime.Now.TimeOfDay).ToUniversalTime().ToString("o")
                : null,
            Notes = NullIfBlank(NotesBox.Text),
        };

        SaveBtn.IsEnabled = false;
        try
        {
            await _income.CreateAsync(req);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "Add Other Income");
            SaveBtn.IsEnabled = true;
        }
    }

    private static string? NullIfBlank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
