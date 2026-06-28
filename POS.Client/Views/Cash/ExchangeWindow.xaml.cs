using System.Linq;
using System.Windows;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Cash;

/// <summary>
/// Log a cash ↔ online exchange (gave cash / received online, or vice versa).
/// Super admin picks the store; store users are pinned to their own store.
/// </summary>
public partial class ExchangeWindow : Window
{
    private readonly ICashExchangeService _exchanges;
    private readonly IStoreService _storeService;
    private readonly bool _isSuperAdmin;
    private readonly string? _preStore;

    public ExchangeWindow(
        ICashExchangeService exchanges,
        IStoreService storeService,
        bool isSuperAdmin,
        string? preStore)
    {
        InitializeComponent();
        _exchanges = exchanges;
        _storeService = storeService;
        _isSuperAdmin = isSuperAdmin;
        _preStore = preStore;

        DirectionCombo.ItemsSource = CashEnums.ExchangeDirectionOptions;
        DirectionCombo.SelectedIndex = 0;
        OnlineModeCombo.ItemsSource = CashEnums.OnlineModeOptions;
        OnlineModeCombo.SelectedIndex = 0;

        if (_isSuperAdmin)
        {
            StorePanel.Visibility = Visibility.Visible;
            Loaded += async (_, _) => await LoadStoresAsync();
        }
    }

    private async Task LoadStoresAsync()
    {
        try
        {
            var stores = await _storeService.GetAllAsync();
            StoreCombo.ItemsSource = stores;
            if (!string.IsNullOrEmpty(_preStore))
                StoreCombo.SelectedItem = stores.FirstOrDefault(s => s.Id == _preStore);
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "New Exchange");
        }
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!decimal.TryParse(AmountBox.Text, out var amount) || amount <= 0)
        {
            DialogService.Warning("Enter an amount greater than 0.", "New Exchange");
            return;
        }

        var storeId = _isSuperAdmin ? (StoreCombo.SelectedItem as Store)?.Id : _preStore;

        var req = new CreateExchangeRequest
        {
            Direction = (DirectionCombo.SelectedItem as CashEnums.Option)?.Value ?? CashEnums.ExchangeOnlineToCash,
            Amount = amount,
            OnlineMode = (OnlineModeCombo.SelectedItem as CashEnums.Option)?.Value ?? "upi",
            StoreId = string.IsNullOrEmpty(storeId) ? null : storeId,
            PartyName = Blank(PartyNameBox.Text),
            PartyMobile = Blank(PartyMobileBox.Text),
            OnlineRef = Blank(OnlineRefBox.Text),
            OnlineAccount = Blank(OnlineAccountBox.Text),
            OnlineBank = Blank(OnlineBankBox.Text),
            Notes = Blank(NotesBox.Text),
        };

        SaveBtn.IsEnabled = false;
        try
        {
            await _exchanges.CreateAsync(req);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "New Exchange");
            SaveBtn.IsEnabled = true;
        }
    }

    private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
