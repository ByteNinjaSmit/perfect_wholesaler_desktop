using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

/// <summary>
/// WhatsApp payment reminders for customers who owe us money. Lists the overdue customers
/// (balance &gt; 0) and sends a reminder per customer or to everyone currently listed.
/// </summary>
public partial class PaymentReminderViewModel : BaseViewModel
{
    private const int MaxFailureLinesShown = 5;

    private readonly IPaymentReminderService _reminders;
    private readonly IPermissionService _permissions;

    [ObservableProperty] private bool _showHistory;
    [ObservableProperty] private string _minAmountText = string.Empty;
    [ObservableProperty] private string _minDaysText = string.Empty;
    [ObservableProperty] private bool _isEmpty;

    public ObservableCollection<OverdueCustomer> Customers { get; } = new();

    /// <summary>Same module permission the party ledger balances use (Parties).</summary>
    public bool CanSendReminders => _permissions.CanRead(AppModules.Parties);

    /// <summary>Paged log of past reminder attempts (the "History" tab).</summary>
    public PaymentReminderHistoryViewModel History { get; }

    /// <summary>History is gated by the same Parties READ permission as the reminders list.</summary>
    public bool CanViewHistory => History.CanViewHistory;

    public PaymentReminderViewModel(
        IPaymentReminderService reminders, IPermissionService permissions, PaymentReminderHistoryViewModel history)
    {
        _reminders = reminders;
        _permissions = permissions;
        History = history;
    }

    // ── Overdue / History tabs ─────────────────────────────────────────

    [RelayCommand]
    public void ShowOverdue() => ShowHistory = false;

    /// <summary>Opens the History tab showing every customer's reminders.</summary>
    [RelayCommand]
    public async Task OpenHistoryAsync()
    {
        if (!CanViewHistory) return;
        ShowHistory = true;
        await History.SetPartyFilterAsync(null, null);
    }

    /// <summary>Opens the History tab narrowed to one customer.</summary>
    [RelayCommand]
    public async Task OpenCustomerHistoryAsync(OverdueCustomer? customer)
    {
        if (customer == null || !CanViewHistory) return;
        ShowHistory = true;
        await History.SetPartyFilterAsync(customer.PartyId, customer.Name);
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (!CanSendReminders) return;

        if (!TryParseFilters(out var minAmount, out var minDays)) return;

        SetBusy(true, "Loading overdue customers…");
        try
        {
            var rows = await _reminders.GetOverdueAsync(minAmount, minDays);
            Customers.Clear();
            foreach (var row in rows.Where(r => r.Balance > 0)) Customers.Add(row);
            IsEmpty = Customers.Count == 0;
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    [RelayCommand]
    public async Task SendReminderAsync(OverdueCustomer? customer)
    {
        if (customer == null || !CanSendReminders) return;

        await RunExclusiveAsync(async () =>
        {
            SetBusy(true, $"Sending reminder to {customer.Name}…");
            try
            {
                var result = await _reminders.SendAsync(customer.PartyId);
                ShowSingleOutcome(customer, result);
            }
            catch (Exception ex) { SetError(ex.Message); return; }
            finally { SetBusy(false, string.Empty); }

            await LoadAsync();
        });
    }

    [RelayCommand]
    public async Task SendBulkRemindersAsync()
    {
        if (!CanSendReminders || Customers.Count == 0) return;
        if (!TryParseFilters(out var minAmount, out var minDays)) return;

        if (!DialogService.Confirm(
                $"Send a WhatsApp payment reminder to {Customers.Count} overdue customer(s)?",
                "Send reminders to all overdue"))
            return;

        await RunExclusiveAsync(async () =>
        {
            SetBusy(true, "Sending reminders…");
            try
            {
                // Send to exactly the customers the user is looking at.
                var request = new SendBulkRemindersRequest
                {
                    PartyIds = Customers.Select(c => c.PartyId).ToList(),
                    MinAmount = minAmount,
                    MinDays = minDays,
                };
                var result = await _reminders.SendBulkAsync(request);
                ShowBulkOutcome(result);
            }
            catch (Exception ex) { SetError(ex.Message); return; }
            finally { SetBusy(false, string.Empty); }

            await LoadAsync();
        });
    }

    // ── Outcome display ────────────────────────────────────────────────

    private static void ShowSingleOutcome(OverdueCustomer customer, SendReminderResult result)
    {
        if (result.DryRun == true)
            DialogService.Info(
                $"Dry run: the reminder for {customer.Name} was not sent (WhatsApp sending is switched off).",
                "Payment reminder");
        else if (result.Sent)
            DialogService.Info($"Payment reminder sent to {customer.Name} ({customer.Mobile}).", "Payment reminder");
        else if (result.Skipped == true)
            DialogService.Warning(
                $"Reminder for {customer.Name} was skipped{FormatReason(result.Status)}.", "Payment reminder");
        else
            DialogService.Error(
                $"Reminder for {customer.Name} could not be sent{FormatReason(result.Status)}.", "Payment reminder");
    }

    private void ShowBulkOutcome(SendBulkRemindersResult result)
    {
        var sb = new StringBuilder();
        if (result.DryRun) sb.AppendLine("Dry run: nothing was actually sent (WhatsApp sending is switched off).");
        sb.AppendLine($"Total: {result.Total}   Sent: {result.Sent}   Skipped: {result.Skipped}   Failed: {result.Failed}");

        var failures = result.Results
            .Where(r => !string.IsNullOrWhiteSpace(r.Error))
            .Take(MaxFailureLinesShown)
            .Select(r => $"- {NameFor(r.PartyId)}: {r.Error}")
            .ToList();
        if (failures.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Issues:");
            failures.ForEach(f => sb.AppendLine(f));
        }

        var message = sb.ToString().TrimEnd();
        if (result.Failed > 0) DialogService.Warning(message, "Payment reminders");
        else DialogService.Info(message, "Payment reminders");
    }

    private string NameFor(string partyId) =>
        Customers.FirstOrDefault(c => c.PartyId == partyId)?.Name ?? partyId;

    private static string FormatReason(string status) =>
        string.IsNullOrWhiteSpace(status) ? string.Empty : $" ({status})";

    // ── Filters ────────────────────────────────────────────────────────

    private bool TryParseFilters(out decimal? minAmount, out int? minDays)
    {
        minAmount = null;
        minDays = null;

        if (!string.IsNullOrWhiteSpace(MinAmountText))
        {
            if (!decimal.TryParse(MinAmountText.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out var amount) || amount < 0)
            {
                DialogService.Warning("Minimum amount must be a non-negative number.", "Validation");
                return false;
            }
            minAmount = amount;
        }

        if (!string.IsNullOrWhiteSpace(MinDaysText))
        {
            if (!int.TryParse(MinDaysText.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture, out var days) || days < 0)
            {
                DialogService.Warning("Minimum days must be a non-negative whole number.", "Validation");
                return false;
            }
            minDays = days;
        }

        return true;
    }
}
