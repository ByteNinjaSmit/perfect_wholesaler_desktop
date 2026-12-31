using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Builds the shared "Pay Supplier / Receive Payment" settlement dialog model for one party. One place for the
/// rules used by the Party Statement screen and the Purchase Report ▸ Supplier Accounts "Pay" action: the server
/// settles against what is owed TODAY (any period on screen is ignored), splits Cash / UPI / Bank across the
/// accounts in scope and allocates the money to the oldest unpaid bills first (FIFO).
/// </summary>
public static class PartySettlementBuilder
{
    public const string NothingOutstandingMessage = "Nothing is outstanding for this party.";
    private const decimal DueEpsilon = 0.01m;

    /// <summary>First day of the current Indian financial year (IST).</summary>
    public static DateTime FinancialYearStart() => StatementPeriods.FinancialYearStart(IstDateTime.Today);

    /// <summary>The settlement view-model, or null (after an info popup) when nothing is outstanding.</summary>
    public static async Task<SaleSettlementViewModel?> BuildAsync(
        IPartyStatementService statements, ICashBankService cashBank, IAuthService auth, string partyId)
    {
        var current = await statements.GetStatementAsync(partyId, FinancialYearStart(), IstDateTime.Today);
        if (current.ClosingBalance <= DueEpsilon)
        {
            DialogService.Info(NothingOutstandingMessage, "Settlement");
            return null;
        }

        var supplier = current.Party.Type == PartyStatementConstants.KindSupplier;
        var detail = new SaleDetail
        {
            Id = partyId,
            BillNo = current.Party.Name,
            StoreId = auth.CurrentUser?.StoreId ?? string.Empty,
            Customer = new SaleCustomerNested { Name = current.Party.Name, Mobile = current.Party.Mobile },
            // Billed (incl. opening) minus settled = what is outstanding now.
            Summary = new SaleSummaryNested
            {
                GrandTotal = current.OpeningBalance + current.Totals.Debit,
                FinalAmount = current.OpeningBalance + current.Totals.Debit,
            },
            PaidAmount = current.Totals.Credit,
        };
        return new SaleSettlementViewModel(
            async req =>
            {
                var r = await statements.SettleAsync(partyId, req);
                return (r.Success, r.Message);
            },
            cashBank, detail,
            accountStoreId: string.IsNullOrWhiteSpace(detail.StoreId) ? null : detail.StoreId,
            accountFilter: null)
        {
            OutstandingCaption = supplier ? "Outstanding to pay the supplier" : "Outstanding to receive from the customer",
            TotalCaption = supplier ? "Total billed by supplier: " : "Total billed to customer: ",
            PaidCaption = supplier ? "Already paid: " : "Already received: ",
            ChooseAccountReason = supplier
                ? SaleSettlementViewModel.ChoosePayingAccountReason
                : SaleSettlementViewModel.ChooseReceivingAccountReason,
        };
    }
}
