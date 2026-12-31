using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Export;

namespace POS.Client.ViewModels.Reports;

/// <summary>The right side: the period, the ledger of the open account and the four headline figures.</summary>
public partial class PartyStatementViewModel
{
    public const string RangeOrderMessage = "The From date cannot be after the To date.";
    public const string NoEntriesMessage = "No bills or payments in this period.";

    private int _ledgerRequest;
    private string? _period = PartyStatementConstants.PeriodFinancialYear;
    private bool _settingDates;

    // The account and period of the ledger on screen: what print, PDF, Excel and WhatsApp act on.
    private string _loadedPartyId = string.Empty;
    private DateTime _loadedFrom;
    private DateTime _loadedTo;

    public IReadOnlyList<CreditChip> PeriodChips { get; } = new[]
    {
        new CreditChip("This month", PartyStatementConstants.PeriodThisMonth),
        new CreditChip("Last month", PartyStatementConstants.PeriodLastMonth),
        new CreditChip("Financial year", PartyStatementConstants.PeriodFinancialYear),
        new CreditChip("All", PartyStatementConstants.PeriodAll),
    };

    [ObservableProperty] private DateTime _dateFrom;
    [ObservableProperty] private DateTime _dateTo;

    [ObservableProperty] private PartyLedger? _ledger;
    public ObservableCollection<LedgerVoucher> Vouchers { get; } = new();
    public CreditListState LedgerState { get; private set; } = null!;

    private void InitLedger()
    {
        LedgerState = new CreditListState(new AsyncRelayCommand(LoadLedgerAsync));
        RefreshPeriodDates();
    }

    // ── Period ─────────────────────────────────────────────────
    /// <summary>A chip's dates follow the IST day (the app stays open overnight).</summary>
    private void RefreshPeriodDates()
    {
        if (_period == null) return;
        var (from, to) = StatementPeriods.Resolve(_period, IstDateTime.Today);
        ApplyDates(from, to);
    }

    private void ApplyDates(DateTime from, DateTime to)
    {
        _settingDates = true;
        DateFrom = from;
        DateTo = to;
        _settingDates = false;
        foreach (var chip in PeriodChips) chip.IsActive = chip.Value == _period;
    }

    private void SetDates(DateTime from, DateTime to)
    {
        _period = null;
        ApplyDates(from.Date, to.Date);
    }

    [RelayCommand]
    private Task SelectPeriodAsync(CreditChip? chip)
    {
        if (chip == null) return Task.CompletedTask;
        _period = chip.Value;
        RefreshPeriodDates();
        return LoadLedgerAsync();
    }

    partial void OnDateFromChanged(DateTime value) => OnDatesTyped();
    partial void OnDateToChanged(DateTime value) => OnDatesTyped();

    private void OnDatesTyped()
    {
        if (_settingDates) return;
        _period = null;
        foreach (var chip in PeriodChips) chip.IsActive = false;
        _ = LoadLedgerAsync();
    }

    // ── Load ───────────────────────────────────────────────────
    public async Task LoadLedgerAsync()
    {
        if (Account == null) return;
        var request = ++_ledgerRequest;
        ShowLedger(null);

        var partyId = Account.PartyId;
        var (from, to) = (DateFrom.Date, DateTo.Date);
        if (from > to)
        {
            LedgerState.Failed(RangeOrderMessage);
            return;
        }
        LedgerState.Start();
        PartyLedger data;
        try { data = await _ledgers.GetLedgerAsync(partyId, from, to); }
        catch (Exception ex)
        {
            if (request == _ledgerRequest) LedgerState.Failed(ex.Message);
            return;
        }
        if (request != _ledgerRequest) return; // another account or period was asked for meanwhile

        (_loadedPartyId, _loadedFrom, _loadedTo) = (partyId, from, to);
        ShowLedger(data);
        LedgerState.Loaded(Vouchers.Count, NoEntriesMessage);
    }

    private void ClearLedger()
    {
        _ledgerRequest++;
        ShowLedger(null);
        LedgerState?.Loaded(1, string.Empty);
    }

    private void ShowLedger(PartyLedger? data)
    {
        Vouchers.Clear();
        foreach (var voucher in data?.Vouchers ?? new List<LedgerVoucher>()) Vouchers.Add(voucher);
        Ledger = data;
        RaiseView();
    }

    // ── Header ─────────────────────────────────────────────────
    public string PartyName => Ledger?.Party.Name is { Length: > 0 } name ? name : Account?.Name ?? string.Empty;

    public string PartyDetails
    {
        get
        {
            var party = Ledger?.Party;
            var mobile = party?.Mobile is { Length: > 0 } m ? m : Account?.Mobile;
            return string.Join("   ·   ", new[]
            {
                string.IsNullOrWhiteSpace(mobile) ? "No mobile number" : $"Mobile {mobile}",
                string.IsNullOrWhiteSpace(party?.Gstin) ? string.Empty : $"GSTIN {party.Gstin}",
                party?.Address?.Trim() ?? string.Empty,
            }.Where(p => p.Length > 0));
        }
    }

    public string LedgerNote => Ledger == null ? string.Empty
        : Ledger.IsFromStatement ? "The server needs an update to show bill items and open bills."
        : "Click a bill to see its items. Double click opens the bill.";

    // ── Tiles: opening + billed − received (or paid) = closing ──
    private decimal BilledAmount => Ledger == null ? 0m : IsSupplier ? Ledger.Totals.Credit : Ledger.Totals.Debit;
    private decimal SettledAmount => Ledger == null ? 0m : IsSupplier ? Ledger.Totals.Debit : Ledger.Totals.Credit;

    public string OpeningText => Ledger == null ? SessionMoney.Blank : PartyBalance.Text(IsSupplier, Ledger.OpeningBalance);
    public string OpeningNote => Ledger == null ? string.Empty : $"Before {ExportFormatting.FormatDate(_loadedFrom)}";

    public string BilledCaption => IsSupplier ? "Purchases billed" : "Sales billed";
    public string BilledText => Ledger == null ? SessionMoney.Blank : SessionMoney.Full(BilledAmount);

    public string BilledNote
    {
        get
        {
            if (Ledger == null) return string.Empty;
            var type = IsSupplier ? PartyStatementConstants.VchPurchase : PartyStatementConstants.VchSales;
            var bills = Vouchers.Where(v => v.VchType == type).ToList();
            var other = BilledAmount - bills.Sum(v => IsSupplier ? v.Credit : v.Debit);
            var count = bills.Count switch { 0 => "No bills", 1 => "1 bill", var n => $"{n} bills" };
            return CashTally.ToPaise(other) > 0 ? $"{count} · other {SessionMoney.Compact(other)}" : count;
        }
    }

    public string SettledCaption => IsSupplier ? "Paid" : "Received";
    public string SettledText => Ledger == null ? SessionMoney.Blank : SessionMoney.Full(SettledAmount);

    public string SettledNote
    {
        get
        {
            if (Ledger == null) return string.Empty;
            var type = IsSupplier ? PartyStatementConstants.VchDebitNote : PartyStatementConstants.VchCreditNote;
            var returns = Vouchers.Where(v => v.VchType == type).Sum(v => IsSupplier ? v.Debit : v.Credit);
            return returns > 0m ? $"Includes returns {SessionMoney.Compact(returns)}" : "No returns";
        }
    }

    public PartyBalanceState ClosingState =>
        Ledger == null ? PartyBalanceState.Nil : PartyBalance.State(IsSupplier, Ledger.ClosingBalance);
    public string ClosingText => Ledger == null ? SessionMoney.Blank : PartyBalance.Text(IsSupplier, Ledger.ClosingBalance);
    public string ClosingWords => Ledger == null ? "Closing balance" : PartyBalance.Words(IsSupplier, Ledger.ClosingBalance);
    public string ClosingNote => Ledger == null ? string.Empty
        : _loadedTo >= IstDateTime.Today ? "Closing, as of today" : $"Closing on {ExportFormatting.FormatDate(_loadedTo)}";

    /// <summary>What is owed today: from the ledger when it runs to today, else from the account list.</summary>
    public decimal CurrentDue =>
        Ledger != null && _loadedTo >= IstDateTime.Today ? Ledger.ClosingBalance : Account?.Balance ?? 0m;

    private void RaiseView()
    {
        foreach (var name in new[]
                 {
                     nameof(HasAccount), nameof(IsSupplier), nameof(PartyName), nameof(PartyDetails), nameof(LedgerNote),
                     nameof(OpeningText), nameof(OpeningNote), nameof(BilledCaption), nameof(BilledText), nameof(BilledNote),
                     nameof(SettledCaption), nameof(SettledText), nameof(SettledNote),
                     nameof(ClosingState), nameof(ClosingText), nameof(ClosingWords), nameof(ClosingNote),
                     nameof(HasLedger), nameof(CanExport), nameof(CanSettle), nameof(SettleButtonText),
                     nameof(CanReturnGoods), nameof(CanSendWhatsApp), nameof(CanRemind), nameof(CanMessage),
                 })
            OnPropertyChanged(name);
    }
}
