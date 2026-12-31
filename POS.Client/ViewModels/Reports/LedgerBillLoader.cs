using POS.Client.Constants;
using POS.Client.Helpers.BillDetail;
using POS.Client.Models;
using POS.Client.Models.BillDetail;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>A bill the screen should show; the view opens the matching existing viewer.</summary>
public abstract record LedgerBillRequest;
public sealed record SaleBillRequest(SaleDetail Sale) : LedgerBillRequest;
public sealed record PurchaseBillRequest(PurchaseInvoice Purchase) : LedgerBillRequest;
public sealed record ReturnBillRequest(BillDetailDocument Document) : LedgerBillRequest;

/// <summary>Loads the document behind a ledger line (sale, purchase or return) for a user who may read it.</summary>
public sealed class LedgerBillLoader
{
    private readonly ISalesService _sales;
    private readonly IPurchaseService _purchases;
    private readonly IPurchaseReturnService _purchaseReturns;
    private readonly IPermissionService _permissions;

    public LedgerBillLoader(ISalesService sales, IPurchaseService purchases,
        IPurchaseReturnService purchaseReturns, IPermissionService permissions)
    {
        _sales = sales;
        _purchases = purchases;
        _purchaseReturns = purchaseReturns;
        _permissions = permissions;
    }

    /// <summary>True when the line has a document to open (money lines have none).</summary>
    public static bool HasDocument(LedgerVoucher voucher) =>
        !string.IsNullOrWhiteSpace(voucher.SourceId)
        && voucher.SourceType is PartyStatementConstants.SourceSale or PartyStatementConstants.SourcePurchase
            or PartyStatementConstants.SourceSaleReturn or PartyStatementConstants.SourcePurchaseReturn;

    public bool MayOpen(LedgerVoucher voucher) => voucher.SourceType switch
    {
        PartyStatementConstants.SourceSale => _permissions.HasModule(AppModules.Sales),
        PartyStatementConstants.SourcePurchase => _permissions.CanSeeSuppliers && _permissions.HasModule(AppModules.Purchases),
        PartyStatementConstants.SourceSaleReturn => _permissions.HasModule(AppModules.Returns),
        PartyStatementConstants.SourcePurchaseReturn => _permissions.CanSeeSuppliers && _permissions.HasModule(AppModules.Returns),
        _ => false,
    };

    /// <summary>Null when the server has no such document any more.</summary>
    public async Task<LedgerBillRequest?> LoadAsync(LedgerVoucher voucher)
    {
        var id = voucher.SourceId!;
        switch (voucher.SourceType)
        {
            case PartyStatementConstants.SourceSale:
                return await _sales.GetDetailAsync(id) is { } sale ? new SaleBillRequest(sale) : null;
            case PartyStatementConstants.SourcePurchase:
                return await _purchases.GetByIdAsync(id) is { } purchase ? new PurchaseBillRequest(purchase) : null;
            case PartyStatementConstants.SourceSaleReturn:
                return await _sales.GetSaleReturnByIdAsync(id) is { } back
                    ? new ReturnBillRequest(SaleReturnBillDetailMapper.From(back)) : null;
            case PartyStatementConstants.SourcePurchaseReturn:
                return await _purchaseReturns.GetByIdAsync(id) is { } sent
                    ? new ReturnBillRequest(PurchaseReturnBillDetailMapper.From(sent)) : null;
            default:
                return null;
        }
    }
}
