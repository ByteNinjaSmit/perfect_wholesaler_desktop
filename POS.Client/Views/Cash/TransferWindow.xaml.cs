using System.Collections.Generic;
using System.Windows;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Cash;

/// <summary>Move money between two accounts (posts an out + in pair server-side).</summary>
public partial class TransferWindow : Window
{
    private readonly ICashBankService _cashBank;

    public TransferWindow(ICashBankService cashBank, List<Account> accounts)
    {
        InitializeComponent();
        _cashBank = cashBank;
        FromCombo.ItemsSource = accounts;
        ToCombo.ItemsSource = accounts;
        if (accounts.Count > 0) FromCombo.SelectedIndex = 0;
        if (accounts.Count > 1) ToCombo.SelectedIndex = 1;
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (FromCombo.SelectedItem is not Account from || ToCombo.SelectedItem is not Account to)
        {
            DialogService.Warning("Select both accounts.", "Transfer");
            return;
        }
        if (from.Id == to.Id)
        {
            DialogService.Warning("Choose two different accounts.", "Transfer");
            return;
        }
        if (!decimal.TryParse(AmountBox.Text, out var amount) || amount <= 0)
        {
            DialogService.Warning("Enter an amount greater than 0.", "Transfer");
            return;
        }

        var req = new TransferRequest
        {
            FromAccountId = from.Id,
            ToAccountId = to.Id,
            Amount = amount,
            Note = string.IsNullOrWhiteSpace(NoteBox.Text) ? null : NoteBox.Text.Trim(),
        };

        SaveBtn.IsEnabled = false;
        try
        {
            await _cashBank.TransferAsync(req);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "Transfer");
            SaveBtn.IsEnabled = true;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
