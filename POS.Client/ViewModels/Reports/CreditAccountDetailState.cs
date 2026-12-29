using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// "Bills / items" and "Payments" of one Credit Statement account (the lower pane and the View window). Loaded when
/// an account is picked; the newest pick always wins, so a slow older reply is dropped.
/// </summary>
public sealed partial class CreditAccountDetailState : ObservableObject
{
    private readonly ICreditStatementService _service;
    private int _generation;
    private string _error = string.Empty;

    public ObservableCollection<CreditAccountItem> Items { get; } = new();
    public ObservableCollection<CreditHistoryRow> Payments { get; } = new();

    [ObservableProperty] private CreditStatementRow? _account;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Message), nameof(HasMessage))]
    private bool _isLoading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Message), nameof(HasMessage), nameof(ShowItems))]
    private bool _showPayments;

    public bool ShowItems => !ShowPayments;

    /// <summary>What to say instead of an empty grid; empty while there are rows.</summary>
    public string Message =>
        Account == null ? CreditStatementConstants.SelectAccountHint
        : IsLoading ? CreditStatementConstants.LoadingDetail
        : _error.Length > 0 ? _error
        : ShowPayments ? (Payments.Count == 0 ? CreditStatementConstants.NoPayments : string.Empty)
        : Items.Count == 0 ? CreditStatementConstants.NoItems : string.Empty;

    public bool HasMessage => Message.Length > 0;

    public CreditAccountDetailState(ICreditStatementService service) => _service = service;

    [RelayCommand] private void ShowBillsTab() => ShowPayments = false;
    [RelayCommand] private void ShowPaymentsTab() => ShowPayments = true;

    public void Clear()
    {
        _generation++;
        Reset(null);
        IsLoading = false;
        Raise();
    }

    public async Task LoadAsync(CreditStatementRow row, string? scope, string? storeId)
    {
        var mine = ++_generation;
        Reset(row);
        IsLoading = true;
        Raise();
        try
        {
            var detail = await _service.GetAccountAsync(
                new CreditAccountQuery(row.Kind, row.AccountId, row.Direction, scope, storeId));
            if (mine != _generation) return;
            foreach (var item in detail.Items) Items.Add(item);
            foreach (var payment in detail.Payments) Payments.Add(payment);
        }
        catch (Exception ex)
        {
            if (mine != _generation) return;
            _error = ex.Message;
        }
        IsLoading = false;
        Raise();
    }

    private void Reset(CreditStatementRow? row)
    {
        Items.Clear();
        Payments.Clear();
        _error = string.Empty;
        Account = row;
    }

    private void Raise()
    {
        OnPropertyChanged(nameof(Message));
        OnPropertyChanged(nameof(HasMessage));
    }
}
