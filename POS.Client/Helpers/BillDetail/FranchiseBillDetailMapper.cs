using POS.Client.Models;
using POS.Client.Models.BillDetail;
using static POS.Client.Helpers.BillDetail.BillDetailFormat;

namespace POS.Client.Helpers.BillDetail;

/// <summary>
/// Franchise sale (warehouse → store, same <see cref="SaleDetail"/> shape) → read-only
/// <see cref="BillDetailDocument"/>. Reuses the sale lines / totals / payments.
/// </summary>
public static class FranchiseBillDetailMapper
{
    public const string DefaultWarehouseName = "Warehouse (Central)";

    public static BillDetailDocument From(SaleDetail d, string? warehouseName, string? storeName)
    {
        ArgumentNullException.ThrowIfNull(d);
        var lines     = SaleBillDetailMapper.BuildLines(d);
        var warehouse = string.IsNullOrWhiteSpace(warehouseName) ? DefaultWarehouseName : warehouseName.Trim();
        var buyer     = string.IsNullOrWhiteSpace(storeName)
            ? (string.IsNullOrWhiteSpace(d.Customer?.Name) ? "—" : d.Customer!.Name)
            : storeName.Trim();

        return new BillDetailDocument
        {
            Title         = TitleFranchiseSale,
            BillNo        = d.BillNo,
            BillDate      = d.BillDate,
            StatusLabel   = StatusLabel(d.Status),
            BillTypeLabel = SaleBillDetailMapper.BillTypeLabel(d),
            ScopeLabel    = $"{warehouse} -> {buyer}",
            Party = new BillParty
            {
                Heading = "Buyer store",
                Name    = buyer,
                Mobile  = d.Customer?.Mobile  ?? string.Empty,
                Address = d.Customer?.Address ?? string.Empty,
                Gstin   = d.Customer?.Gstin   ?? string.Empty,
            },
            HeaderFields = SaleBillDetailMapper.BuildHeaderFields(d, includeSalesman: false),
            Lines        = lines,
            Totals       = SaleBillDetailMapper.BuildTotals(d),
            TaxSummary   = BuildTaxSummary(lines),
            Payments     = SaleBillDetailMapper.BuildPayments(d),
            GrandTotal   = d.BillTotal,
        };
    }
}
