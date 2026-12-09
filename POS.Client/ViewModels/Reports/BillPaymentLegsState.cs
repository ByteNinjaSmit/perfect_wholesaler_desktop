using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Models;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// State of the "payments received on the selected bill" strip shared by the Franchise and Warehouse sale lists
/// (composition, not inheritance): the money-history legs of one bill, loaded lazily when the selection changes.
/// A newer selection cancels the older load, so a slow response can never overwrite the strip of another bill.
/// </summary>
public sealed partial class BillPaymentLegsState : ObservableObject
{
    public const string SelectBillHint = "Select a bill to see its payments.";
    public const string LoadingHint = "Loading payments…";
    public const string NoPaymentsMessage = "No payment received (full credit)";
    public const string LoadFailedPrefix = "Could not load payments: ";

    /// <summary>The payment legs of the selected bill, oldest first as the server returns them.</summary>
    public ObservableCollection<FranchisePaymentLeg> Legs { get; } = new();

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string _message = SelectBillHint;

    private CancellationTokenSource? _cts;

    /// <summary>
    /// Loads the legs of <paramref name="billId"/> (null/empty clears the strip back to the hint).
    /// <paramref name="fetchDetail"/> is the report service's detail call.
    /// </summary>
    public async Task LoadAsync(string? billId, Func<string, Task<SaleDetail?>> fetchDetail)
    {
        _cts?.Cancel();
        var cts = _cts = new CancellationTokenSource();
        var token = cts.Token;

        Legs.Clear();
        if (string.IsNullOrEmpty(billId))
        {
            IsLoading = false;
            Message = SelectBillHint;
            return;
        }

        IsLoading = true;
        Message = LoadingHint;
        try
        {
            var detail = await fetchDetail(billId);
            if (token.IsCancellationRequested) return;

            foreach (var leg in detail?.PaymentLegs ?? new List<FranchisePaymentLeg>())
                Legs.Add(leg);
            Message = Legs.Count == 0 ? NoPaymentsMessage : string.Empty;
        }
        catch (Exception ex)
        {
            if (!token.IsCancellationRequested) Message = LoadFailedPrefix + ex.Message;
        }
        finally
        {
            if (!token.IsCancellationRequested) IsLoading = false;
        }
    }
}
