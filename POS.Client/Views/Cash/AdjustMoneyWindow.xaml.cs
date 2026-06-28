using System.Windows;
using System.Windows.Controls;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Cash;

/// <summary>Manual money in/out against one account (creates an adjustment line).</summary>
public partial class AdjustMoneyWindow : Window
{
    private readonly ICashBankService _cashBank;
    private readonly Account _account;

    public AdjustMoneyWindow(ICashBankService cashBank, Account account)
    {
        InitializeComponent();
        _cashBank = cashBank;
        _account = account;
        AccountText.Text = $"{account.Name}  •  Balance ₹ {account.CurrentBalance:N2}";
        ModeCombo.ItemsSource = CashEnums.PaymentChannelOptions;
        ModeCombo.SelectedIndex = 0;
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!decimal.TryParse(AmountBox.Text, out var amount) || amount <= 0)
        {
            DialogService.Warning("Enter an amount greater than 0.", "Adjust Money");
            return;
        }
        var direction = (DirectionCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? CashEnums.DirectionIn;

        var req = new AdjustMoneyRequest
        {
            Direction = direction,
            Amount = amount,
            Mode = (ModeCombo.SelectedItem as CashEnums.Option)?.Value,
            Party = string.IsNullOrWhiteSpace(PartyBox.Text) ? null : PartyBox.Text.Trim(),
            Note = string.IsNullOrWhiteSpace(NoteBox.Text) ? null : NoteBox.Text.Trim(),
        };

        SaveBtn.IsEnabled = false;
        try
        {
            await _cashBank.AdjustAsync(_account.Id, req);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "Adjust Money");
            SaveBtn.IsEnabled = true;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
