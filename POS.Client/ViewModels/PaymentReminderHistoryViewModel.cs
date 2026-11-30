using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

/// <summary>Display wrapper for one reminder log row (friendly labels + status colour).</summary>
public class PaymentReminderHistoryRow
{
    private static readonly Brush SentBrush = Freeze("#1B7A33");
    private static readonly Brush DryRunBrush = Freeze("#667085");
    private static readonly Brush FailedBrush = Freeze("#C62828");
    private static readonly Brush SkippedBrush = Freeze("#B45309");

    public PaymentReminderHistoryRow(PaymentReminderHistoryEntry entry)
    {
        Entry = entry;
        Date = entry.CreatedAt.HasValue
            ? NormalizeToLocal(entry.CreatedAt.Value).ToString("dd-MMM-yyyy HH:mm", CultureInfo.CurrentCulture)
            : string.Empty;
        StatusLabel = StatusLabelFor(entry.Status);
        StatusBrush = StatusBrushFor(entry.Status);
        SourceLabel = SourceLabelFor(entry.Source);
        Detail = BuildDetail(entry);
    }

    public PaymentReminderHistoryEntry Entry { get; }
    public string Date { get; }
    public string CustomerName => string.IsNullOrWhiteSpace(Entry.PartyName) ? Entry.PartyId : Entry.PartyName;
    public string Mobile => Entry.Mobile;
    public decimal Amount => Entry.Amount;
    public string StatusLabel { get; }
    public Brush StatusBrush { get; }
    public string SourceLabel { get; }
    public string Detail { get; }

    private static DateTime NormalizeToLocal(DateTime value) =>
        value.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(value, DateTimeKind.Utc).ToLocalTime() : value.ToLocalTime();

    private static Brush Freeze(string hex)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return brush;
    }

    private static string StatusLabelFor(string status) => status switch
    {
        PaymentReminderStatus.Sent => "Sent",
        PaymentReminderStatus.DryRun => "Dry run",
        PaymentReminderStatus.Failed => "Failed",
        PaymentReminderStatus.Skipped => "Skipped",
        _ => Humanize(status),
    };

    private static Brush StatusBrushFor(string status) => status switch
    {
        PaymentReminderStatus.Sent => SentBrush,
        PaymentReminderStatus.DryRun => DryRunBrush,
        PaymentReminderStatus.Failed => FailedBrush,
        PaymentReminderStatus.Skipped => SkippedBrush,
        _ => DryRunBrush,
    };

    private static string SourceLabelFor(string source) => source switch
    {
        "manual" => "Manual",
        "bulk" => "Bulk",
        "scheduled" => "Scheduled",
        _ => Humanize(source),
    };

    private static string BuildDetail(PaymentReminderHistoryEntry entry)
    {
        if (!string.IsNullOrWhiteSpace(entry.Error)) return entry.Error!;
        if (!string.IsNullOrWhiteSpace(entry.SkipReason)) return Humanize(entry.SkipReason!);
        return string.Empty;
    }

    /// <summary>"no-mobile" / "dry_run" -> "No mobile" / "Dry run".</summary>
    private static string Humanize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var text = value.Replace('-', ' ').Replace('_', ' ').Trim();
        return char.ToUpperInvariant(text[0]) + text[1..];
    }
}

/// <summary>
/// Paged log of WhatsApp payment reminder attempts (sent / skipped / failed / dry run),
/// optionally narrowed to one customer. Exposes the paging members <c>OpsPagerBar</c> binds to.
/// </summary>
public partial class PaymentReminderHistoryViewModel : BaseViewModel
{
    private const int PageSize = 25;

    private readonly IPaymentReminderService _reminders;
    private readonly IPermissionService _permissions;

    [ObservableProperty] private int _currentPage = 1;
    [ObservableProperty] private int _totalPages = 1;
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private bool _hasNextPage;
    [ObservableProperty] private bool _hasPrevPage;
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private bool _hasPartyFilter;
    [ObservableProperty] private string _partyFilterLabel = string.Empty;

    private string? _partyId;

    public ObservableCollection<PaymentReminderHistoryRow> Items { get; } = new();

    /// <summary>Same module permission as the reminders list (Parties READ).</summary>
    public bool CanViewHistory => _permissions.CanRead(AppModules.Parties);

    public PaymentReminderHistoryViewModel(IPaymentReminderService reminders, IPermissionService permissions)
    {
        _reminders = reminders;
        _permissions = permissions;
    }

    /// <summary>Narrows the log to one customer (null/empty clears the filter) and reloads from page 1.</summary>
    public async Task SetPartyFilterAsync(string? partyId, string? partyName)
    {
        _partyId = string.IsNullOrWhiteSpace(partyId) ? null : partyId;
        HasPartyFilter = _partyId != null;
        PartyFilterLabel = HasPartyFilter ? $"Customer: {partyName}" : string.Empty;
        CurrentPage = 1;
        await LoadAsync();
    }

    [RelayCommand]
    public async Task ClearPartyFilterAsync() => await SetPartyFilterAsync(null, null);

    [RelayCommand]
    public async Task RefreshAsync()
    {
        CurrentPage = 1;
        await LoadAsync();
    }

    [RelayCommand]
    public async Task NextPageAsync()
    {
        if (!HasNextPage) return;
        CurrentPage++;
        await LoadAsync();
    }

    [RelayCommand]
    public async Task PrevPageAsync()
    {
        if (!HasPrevPage) return;
        CurrentPage--;
        await LoadAsync();
    }

    public async Task LoadAsync()
    {
        if (!CanViewHistory) return;

        SetBusy(true, "Loading reminder history…");
        try
        {
            var page = await _reminders.GetHistoryAsync(_partyId, CurrentPage, PageSize);
            Items.Clear();
            foreach (var entry in page.Items) Items.Add(new PaymentReminderHistoryRow(entry));

            TotalCount = page.Total;
            TotalPages = Math.Max(1, (int)Math.Ceiling(page.Total / (double)PageSize));
            HasNextPage = CurrentPage < TotalPages;
            HasPrevPage = CurrentPage > 1;
            IsEmpty = Items.Count == 0;
        }
        catch (Exception ex)
        {
            SetError($"Failed to load reminder history: {ex.Message}");
            IsEmpty = Items.Count == 0;
        }
        finally { SetBusy(false, string.Empty); }
    }
}
