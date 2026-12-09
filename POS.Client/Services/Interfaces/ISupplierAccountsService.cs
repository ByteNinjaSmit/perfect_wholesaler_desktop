using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>Purchase Report ▸ Supplier Accounts: per-supplier purchases / paid / outstanding and the payments made to a supplier.</summary>
public interface ISupplierAccountsService
{
    /// <summary>Suppliers of the filtered purchase set (same date / store / search / financial-year filters as the list).</summary>
    Task<SupplierAccountsDto> GetAccountsAsync(ReportQuery query);

    /// <summary>Every payment made to <paramref name="supplierId"/> (against bills, FIFO settlements, advances), newest first.</summary>
    Task<SupplierPaymentsDto> GetPaymentsAsync(string supplierId, ReportQuery query);
}
