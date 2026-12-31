using CommunityToolkit.Mvvm.Input;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;

namespace POS.Client.ViewModels.Reports;

/// <summary>What can be done with the open account: money, goods, reminder, message, opening a bill.</summary>
public partial class PartyStatementViewModel
{
    private const decimal DueEpsilon = 0.01m;
    private const string NoBillAccessMessage = "You do not have access to open this bill.";
    private const string BillGoneMessage = "The bill could not be loaded.";

    /// <summary>Raised with a ready settlement form; the view hosts it in a window and refreshes after it.</summary>
    public event Action<SaleSettlementViewModel>? SettleRequested;

    /// <summary>Raised with the document behind a ledger line.</summary>
    public event Action<LedgerBillRequest>? BillViewRequested;

    /// <summary>Raised after a return screen was opened, so a statement window can get out of the way.</summary>
    public event Action? NavigatedAway;

    private Action<PartyMessageRequest>? _messageRequested;

    /// <summary>The message window. The Message button shows only while one is attached.</summary>
    public event Action<PartyMessageRequest>? MessageRequested
    {
        add { _messageRequested += value; OnPropertyChanged(nameof(CanMessage)); }
        remove { _messageRequested -= value; OnPropertyChanged(nameof(CanMessage)); }
    }

    public bool CanSettle => CanManage && HasLedger && CurrentDue > DueEpsilon;
    public string SettleButtonText => IsSupplier ? "Pay supplier" : "Receive payment";
    public bool CanReturnGoods => CanManage && HasAccount;
    /// <summary>Reminders are a customer thing.</summary>
    public bool CanRemind => CanManage && !IsSupplier && HasLedger && CurrentDue > DueEpsilon;
    public bool CanMessage => _messageRequested != null && HasAccount && MobileNumber.Length > 0;

    private string MobileNumber =>
        (Ledger?.Party.Mobile is { Length: > 0 } mobile ? mobile : Account?.Mobile)?.Trim() ?? string.Empty;

    /// <summary>Pay the supplier / receive from the customer through Cash &amp; Bank accounts.</summary>
    [RelayCommand]
    private Task SettleAsync() => !CanSettle ? Task.CompletedTask : RunActionAsync("Checking outstanding…", async () =>
    {
        var settlement = await PartySettlementBuilder.BuildAsync(_statements, _cashBank, _auth, _loadedPartyId);
        SetBusy(false);
        if (settlement != null) SettleRequested?.Invoke(settlement);
    });

    /// <summary>Settle with goods: the matching return screen.</summary>
    [RelayCommand]
    private void ReturnGoods()
    {
        if (!CanReturnGoods) return;
        _navigation.NavigateTo(IsSupplier ? "PurchaseReturn" : "SaleReturn");
        NavigatedAway?.Invoke();
    }

    [RelayCommand]
    private Task RemindAsync()
    {
        if (!CanRemind) return Task.CompletedTask;
        var (partyId, name, mobile, due) = (_loadedPartyId, PartyName, MobileNumber, CurrentDue);
        if (!DialogService.Confirm(
                $"Send a WhatsApp payment reminder to {name} for {SessionMoney.Full(due)}?", "Payment reminder"))
            return Task.CompletedTask;

        return RunActionAsync("Sending reminder…", async () =>
        {
            var result = await _reminders.SendAsync(partyId);
            SetBusy(false);
            PaymentReminderText.Report(result, name, mobile);
        });
    }

    [RelayCommand]
    private void Message()
    {
        if (!CanMessage) return;
        _messageRequested?.Invoke(new PartyMessageRequest(PartyName, MobileNumber,
            IsSupplier ? 0m : Math.Max(CurrentDue, 0m)));
    }

    /// <summary>Double click on a bill or return line: the existing viewer of that document.</summary>
    [RelayCommand]
    private Task OpenBillAsync(object? line)
    {
        // A double click on an item inside an opened bill arrives with the item: nothing to open for that.
        if (line is not LedgerVoucher voucher || !LedgerBillLoader.HasDocument(voucher)) return Task.CompletedTask;
        if (!_bills.MayOpen(voucher))
        {
            DialogService.Info(NoBillAccessMessage, "Party Statement");
            return Task.CompletedTask;
        }
        return RunActionAsync("Opening bill…", async () =>
        {
            var request = await _bills.LoadAsync(voucher) ?? throw new InvalidOperationException(BillGoneMessage);
            SetBusy(false);
            BillViewRequested?.Invoke(request);
        });
    }

    /// <summary>One action at a time (a double click never posts or sends twice); a failure is shown.</summary>
    private Task RunActionAsync(string busyText, Func<Task> action) => RunExclusiveAsync(async () =>
    {
        SetBusy(true, busyText);
        try
        {
            await action();
            SetBusy(false);
        }
        catch (Exception ex) { SetError(ex.Message); }
    });
}
