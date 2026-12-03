using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Recipient picker for "Send on WhatsApp" on any report screen. Lists the staff
/// the server says are within the sender's scope (super admins + scope managers
/// pre-checked) and posts the share. One dialog serves every report.
/// </summary>
public partial class ReportShareDialogViewModel : BaseViewModel
{
    private readonly IReportShareService _shares;

    public ReportShareContext Context { get; }
    public ObservableCollection<ShareRecipientOption> Recipients { get; } = new();

    [ObservableProperty] private string _selectionSummary = string.Empty;
    [ObservableProperty] private bool _isEmpty;

    /// <summary>Set once the share was accepted; the view closes and reports it.</summary>
    public ReportShareResult? Result { get; private set; }

    /// <summary>Raised to close the dialog (true = sent).</summary>
    public event Action<bool>? CloseRequested;

    public string Heading => $"{Context.ReportName} · {Context.PeriodLabel} · {Context.ScopeLabel}";

    public ReportShareDialogViewModel(IReportShareService shares, ReportShareContext context)
    {
        _shares = shares;
        Context = context;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        SetBusy(true, "Loading recipients…");
        try
        {
            var list = await _shares.GetRecipientsAsync(Context.ReportType, Context.Filters.StoreId);
            Recipients.Clear();
            foreach (var r in list)
            {
                r.IsSelected = r.IsDefault;
                r.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(ShareRecipientOption.IsSelected)) RefreshSummary();
                };
                Recipients.Add(r);
            }
            IsEmpty = Recipients.Count == 0;
            RefreshSummary();
            SetBusy(false);
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
    }

    [RelayCommand]
    private void SelectAll() { foreach (var r in Recipients) r.IsSelected = true; }

    [RelayCommand]
    private void SelectNone() { foreach (var r in Recipients) r.IsSelected = false; }

    [RelayCommand]
    private Task SendAsync() => RunExclusiveAsync(SendCoreAsync);

    private async Task SendCoreAsync()
    {
        var ids = Recipients.Where(r => r.IsSelected).Select(r => r.UserId).ToList();
        if (ids.Count == 0)
        {
            SetError("Pick at least one recipient.");
            return;
        }

        SetBusy(true, "Sending…");
        try
        {
            Result = await _shares.ShareAsync(new ReportShareRequest
            {
                ReportType = Context.ReportType,
                Filters = Context.Filters,
                RecipientUserIds = ids,
            }, Context.FinancialYearId);
            SetBusy(false);
            CloseRequested?.Invoke(true);
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
    }

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(false);

    private void RefreshSummary()
    {
        var n = Recipients.Count(r => r.IsSelected);
        SelectionSummary = $"{n} of {Recipients.Count} selected";
    }
}
