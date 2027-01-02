using System.Linq;
using System.Windows;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.Views.Common;

namespace POS.Client.Views.BranchRequests;

/// <summary>
/// Request detail. Warehouse users (canAction) see:
///   pending  → Approve (approved qty editable per line) / Reject (reason required)
///   approved → Mark Fulfilled (optionally linking the transfer that was sent)
/// Everyone else gets a read-only view.
/// </summary>
public partial class BranchRequestDetailWindow : Window
{
    private sealed record TransferChoice(string Id, string Display);

    private readonly BranchRequest _request;
    private readonly IBranchRequestService _requests;
    private readonly ITransferService _transfers;
    private bool _changed;

    public BranchRequestDetailWindow(
        BranchRequest request, IBranchRequestService requests, ITransferService transfers, bool canAction)
    {
        InitializeComponent();
        _request = request;
        _requests = requests;
        _transfers = transfers;

        TitleText.Text = $"📨  {request.RefNo} — {request.StoreName}";
        MetaText.Text = $"Requested {request.DateDisplay} by {request.RequestedByName}   ·   Priority: {request.PriorityLabel}\n" +
                        $"Status: {request.StatusLabel}" +
                        (string.IsNullOrWhiteSpace(request.Notes) ? string.Empty : $"\nNotes: {request.Notes}") +
                        (string.IsNullOrWhiteSpace(request.DecisionNote) ? string.Empty : $"\nWarehouse note: {request.DecisionNote}");

        // Pending: approved qty defaults to requested qty so the warehouse only edits exceptions.
        if (request.IsPending && canAction)
            foreach (var i in request.Items) i.ApprovedQty = i.Qty;

        ItemsGrid.ItemsSource = request.Items;
        ItemsGrid.IsReadOnly = !(request.IsPending && canAction);
        ApprovedCol.IsReadOnly = !(request.IsPending && canAction);
        ApprovedCol.Header = ApprovedCol.IsReadOnly ? "Approved" : "Approved ✎";
        ApprovedCol.Visibility = request.IsPending && !canAction ? Visibility.Collapsed : Visibility.Visible;

        if (canAction && request.IsPending)
        {
            ApproveBtn.Visibility = Visibility.Visible;
            RejectBtn.Visibility = Visibility.Visible;
        }
        if (canAction && request.IsApproved)
        {
            FulfilBtn.Visibility = Visibility.Visible;
            FulfilPanel.Visibility = Visibility.Visible;
            Loaded += async (_, _) => await LoadTransfersAsync();
        }
    }

    private async Task LoadTransfersAsync()
    {
        try
        {
            var page = await _transfers.GetTransfersAsync(status: null, search: null, page: 1, limit: 30);
            var choices = new List<TransferChoice> { new(string.Empty, "— none —") };
            choices.AddRange(page.Items
                .Where(t => t.Store?.Id == _request.Store?.Id && t.Status is not (TransferStatuses.Cancelled or TransferStatuses.Returned))
                .Select(t => new TransferChoice(t.Id, $"{t.DisplayRef}  ·  {t.StatusLabel}  ·  {t.TotalQty:0.##} units")));
            TransferCombo.ItemsSource = choices;
            TransferCombo.SelectedIndex = 0;
        }
        catch (Exception ex) { DialogService.Error(ex.Message, "Branch Request"); }
    }

    private async void Approve_Click(object sender, RoutedEventArgs e)
    {
        ItemsGrid.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Row, true);
        if (_request.Items.Any(i => i.ApprovedQty < 0 || i.ApprovedQty > i.Qty))
        {
            DialogService.Warning("Approved quantity must be between 0 and the requested quantity.", "Branch Request");
            return;
        }
        if (_request.Items.All(i => i.ApprovedQty <= 0))
        {
            DialogService.Warning("Approve at least one item, or reject the request instead.", "Branch Request");
            return;
        }

        if (!DialogService.Confirm("Approve this request with the quantities shown?", "Branch Request")) return;
        await RunAsync(() => _requests.ApproveAsync(_request.Id, new ApproveBranchRequestRequest
        {
            Items = _request.Items.Select(i => new ApproveBranchRequestLine
            {
                ProductId = i.Product?.Id ?? string.Empty, ApprovedQty = i.ApprovedQty,
            }).ToList(),
        }));
    }

    private async void Reject_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new TextInputDialog("Reject Request", "Reason for rejecting (the store will see this):") { Owner = this };
        if (dlg.ShowDialog() != true) return;
        await RunAsync(() => _requests.RejectAsync(_request.Id, dlg.Value));
    }

    private async void Fulfil_Click(object sender, RoutedEventArgs e)
    {
        var transferId = (TransferCombo.SelectedItem as TransferChoice)?.Id;
        if (!DialogService.Confirm("Mark this request as fulfilled? Stock movement follows the linked transfer.", "Branch Request")) return;
        await RunAsync(() => _requests.FulfilAsync(_request.Id, new FulfilBranchRequestRequest
        {
            TransferId = string.IsNullOrEmpty(transferId) ? null : transferId,
        }));
    }

    private async Task RunAsync(Func<Task<BranchRequest?>> action)
    {
        ApproveBtn.IsEnabled = RejectBtn.IsEnabled = FulfilBtn.IsEnabled = false;
        try
        {
            await action();
            _changed = true;
            DialogResult = true;
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "Branch Request");
            ApproveBtn.IsEnabled = RejectBtn.IsEnabled = FulfilBtn.IsEnabled = true;
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        if (!_changed) DialogResult = false;
        Close();
    }
}
