using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// "Receive from branch" dialog of Reports ▸ Franchise Sale List ▸ Branch Accounts: the branch's totals, its
/// outstanding dues, old balance included (oldest first — the order the server applies a receipt in), its payment history and the shared
/// receive form (Cash / UPI-Bank legs with account pickers, <see cref="SaleSettlementViewModel"/>).
/// One receipt is posted to <c>POST /franchise-sales/branches/:storeId/settle</c>; the server allocates it FIFO across
/// the bills in a single transaction, so nothing is allocated client-side.
/// </summary>
public partial class BranchReceiveViewModel : BaseViewModel
{
    public const string OutstandingCaptionText = "Outstanding from this branch";
    public const string TotalCaptionText = "Old balance + sales: Rs. ";
    public const string PaidCaptionText = "Already received: Rs. ";
    public const string WindowTitlePrefix = "Receive from Branch — ";

    private readonly IFranchiseSalesService _franchise;
    private readonly ICashBankService _cashBank;
    private readonly string _storeId;
    private readonly string? _financialYearId;

    public string BranchName { get; }
    public string WindowTitle => WindowTitlePrefix + BranchName;

    [ObservableProperty] private FranchiseBranchTotals _totals = new();
    [ObservableProperty] private SaleSettlementViewModel? _settlement;

    /// <summary>The branch's unpaid bills, oldest first (the FIFO order of a receipt).</summary>
    public ObservableCollection<FranchiseOutstandingBill> OutstandingBills { get; } = new();

    /// <summary>Every payment received from the branch, newest first.</summary>
    public ObservableCollection<FranchiseBranchPayment> Payments { get; } = new();

    public bool HasPayments => Payments.Count > 0;
    public bool HasNoPayments => Payments.Count == 0;

    /// <summary>Raised after a receipt is saved so the host closes the dialog (and refreshes the report).</summary>
    public event Action? Settled;

    public BranchReceiveViewModel(IFranchiseSalesService franchise, ICashBankService cashBank, FranchiseBranchAccount branch, string? financialYearId)
    {
        _franchise = franchise;
        _cashBank = cashBank;
        _storeId = branch.StoreId;
        _financialYearId = financialYearId;
        BranchName = branch.StoreName;
    }

    /// <summary>Loads the branch detail, then builds + loads the receive form against the current outstanding.</summary>
    public async Task LoadAsync()
    {
        SetBusy(true, "Loading branch account…");
        try
        {
            var detail = await _franchise.GetBranchAccountAsync(_storeId, _financialYearId);
            Totals = detail.Totals;
            OutstandingBills.Clear();
            foreach (var bill in detail.OutstandingBills) OutstandingBills.Add(bill);
            Payments.Clear();
            foreach (var payment in detail.Payments) Payments.Add(payment);
            OnPropertyChanged(nameof(HasPayments));
            OnPropertyChanged(nameof(HasNoPayments));

            var form = CreateSettlement(detail.Totals);
            form.Settled += () => Settled?.Invoke();
            Settlement = form;
            SetBusy(false, string.Empty);
            await form.LoadAsync();
        }
        catch (Exception ex) { SetError(ex.Message); }
    }

    /// <summary>
    /// The shared receive form over a synthetic "bill" that stands for the whole branch: billed = received + outstanding,
    /// so its due is exactly the branch outstanding. Money lands in head-office (business-level) Cash &amp; Bank accounts.
    /// </summary>
    private SaleSettlementViewModel CreateSettlement(FranchiseBranchTotals totals)
    {
        var branchBill = new SaleDetail
        {
            Id = _storeId,
            BillNo = BranchName,
            Summary = new SaleSummaryNested
            {
                GrandTotal = totals.Received + totals.Outstanding,
                FinalAmount = totals.Received + totals.Outstanding,
            },
            PaidAmount = totals.Received,
        };
        return new SaleSettlementViewModel(
            async request =>
            {
                var response = await _franchise.SettleBranchAsync(_storeId, request, _financialYearId);
                return (response.Success, response.Message);
            },
            _cashBank, branchBill,
            accountStoreId: null,
            accountFilter: a => string.IsNullOrEmpty(a.ScopeStoreId))
        {
            OutstandingCaption = OutstandingCaptionText,
            TotalCaption = TotalCaptionText,
            PaidCaption = PaidCaptionText,
        };
    }
}
