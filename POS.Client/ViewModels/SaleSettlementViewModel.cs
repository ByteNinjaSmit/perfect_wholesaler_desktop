using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

/// <summary>
/// Drives the "Settlement" tab of the sale viewer: lists the Cash &amp; Bank
/// accounts in the sale's store scope, lets the user receive a full or partial
/// payment against an outstanding credit bill, and posts it via the sales
/// settle endpoint (which bumps paidAmount + records the Cash &amp; Bank inflow).
/// </summary>
public partial class SaleSettlementViewModel : BaseViewModel
{
    private readonly ISalesService _sales;
    private readonly ICashBankService _cashBank;
    private readonly SaleDetail _sale;

    /// <summary>Raised after a successful settlement so the host can refresh + close.</summary>
    public event Action? Settled;

    public string BillNo => _sale.BillNo;
    public string CustomerName => _sale.Customer?.Name ?? string.Empty;
    public decimal BillTotal => _sale.BillTotal;
    public decimal PaidAmount => _sale.PaidAmount;

    [ObservableProperty] private decimal _amountDue;
    [ObservableProperty] private decimal _amount;
    [ObservableProperty] private string _note = string.Empty;

    public ObservableCollection<Account> Accounts { get; } = new();
    [ObservableProperty] private Account? _selectedAccount;

    public SaleSettlementViewModel(ISalesService sales, ICashBankService cashBank, SaleDetail sale)
    {
        _sales = sales;
        _cashBank = cashBank;
        _sale = sale;
        AmountDue = sale.AmountDue;
        Amount = sale.AmountDue;
    }

    /// <summary>Load the accounts available in the sale's store scope.</summary>
    public async Task LoadAsync()
    {
        SetBusy(true, "Loading accounts…");
        try
        {
            var storeId = string.IsNullOrWhiteSpace(_sale.StoreId) ? null : _sale.StoreId;
            var accounts = await _cashBank.GetAccountsAsync(storeId);
            Accounts.Clear();
            foreach (var a in accounts.Where(a => a.IsActive))
                Accounts.Add(a);
            // Default to the cash drawer, else the first account.
            SelectedAccount = Accounts.FirstOrDefault(a => a.IsCash) ?? Accounts.FirstOrDefault();
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    private bool CanReceive() =>
        SelectedAccount != null && Amount > 0 && Amount <= AmountDue + 0.01m;

    [RelayCommand(CanExecute = nameof(CanReceive))]
    private async Task ReceiveAsync()
    {
        if (SelectedAccount == null) { SetError("Select an account to receive the money into."); return; }
        if (Amount <= 0) { SetError("Enter an amount greater than zero."); return; }
        if (Amount - AmountDue > 0.01m)
        {
            SetError($"Amount exceeds the pending due of Rs. {AmountDue:N2}.");
            return;
        }

        if (!DialogService.Confirm(
                $"Receive Rs. {Amount:N2} into {SelectedAccount.Name} against bill {BillNo}?",
                "Receive Payment"))
            return;

        SetBusy(true, "Receiving payment…");
        try
        {
            var request = new SettleSaleRequest
            {
                Amount = decimal.Round(Amount, 2),
                Method = SelectedAccount.Type,   // cash | bank | upi
                AccountId = SelectedAccount.Id,
                Note = Note?.Trim() ?? string.Empty,
            };
            var result = await _sales.SettleAsync(_sale.Id, request);
            if (result.Success)
            {
                SetBusy(false, string.Empty);
                DialogService.Info($"Payment of Rs. {Amount:N2} received against bill {BillNo}.", "Payment Received");
                Settled?.Invoke();
            }
            else { SetError(result.Message); }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { if (IsBusy) SetBusy(false, string.Empty); }
    }

    partial void OnAmountChanged(decimal value) => ReceiveCommand.NotifyCanExecuteChanged();
    partial void OnSelectedAccountChanged(Account? value) => ReceiveCommand.NotifyCanExecuteChanged();
}
