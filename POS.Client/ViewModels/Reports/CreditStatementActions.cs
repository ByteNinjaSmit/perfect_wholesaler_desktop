using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// "Which window for which account" of the Credit Statement. The server says whether an account can be settled
/// (<c>canSettle</c> / <c>viewOnly</c>); here that is combined with the permission of the endpoint each existing
/// window calls, and the window's input is prepared.
/// </summary>
public sealed class CreditStatementActions
{
    private readonly ICreditStatementService _statement;
    private readonly IFranchiseSalesService _franchise;
    private readonly ICashBankService _cashBank;
    private readonly IPartyStatementService _parties;
    private readonly IStaffSettlementService _staff;
    private readonly IExpenseService _expenses;
    private readonly IFinancialYearService _financialYears;
    private readonly IAuthService _auth;
    private readonly IPermissionService _permissions;
    private readonly ITabularExportService _exporter;

    public CreditStatementActions(
        ICreditStatementService statement, IFranchiseSalesService franchise, ICashBankService cashBank,
        IPartyStatementService parties, IStaffSettlementService staff, IExpenseService expenses,
        IFinancialYearService financialYears, IAuthService auth, IPermissionService permissions,
        ITabularExportService exporter)
    {
        _statement = statement;
        _franchise = franchise;
        _cashBank = cashBank;
        _parties = parties;
        _staff = staff;
        _expenses = expenses;
        _financialYears = financialYears;
        _auth = auth;
        _permissions = permissions;
        _exporter = exporter;
    }

    // ═══ Sections ═══════════════════════════════════════════════
    public static bool CanReadSection(string kind, IPermissionService permissions) => kind switch
    {
        CreditStatementConstants.KindCustomer => permissions.CanRead(AppModules.Sales)
            || permissions.CanUseWarehouseModule(AppModules.WarehouseSales, PermissionAction.Read),
        CreditStatementConstants.KindFranchise => permissions.CanRead(AppModules.FranchiseSales),
        CreditStatementConstants.KindSupplier => permissions.CanSeeSuppliers && permissions.CanRead(AppModules.Purchases),
        CreditStatementConstants.KindStaff => permissions.CanRead(AppModules.StaffSalary),
        CreditStatementConstants.KindExpense => permissions.CanRead(AppModules.Expenses),
        _ => false,
    };

    /// <summary>The screen (menu item and navigation) opens when any section is readable.</summary>
    public static bool CanOpen(IPermissionService permissions) =>
        CreditStatementConstants.AccountKinds.Any(kind => CanReadSection(kind, permissions));

    public static bool CanExportSection(string kind, IPermissionService permissions) => kind switch
    {
        CreditStatementConstants.KindCustomer => permissions.CanExport(AppModules.Sales)
            || permissions.CanUseWarehouseModule(AppModules.WarehouseSales, PermissionAction.Export),
        CreditStatementConstants.KindFranchise => permissions.CanExport(AppModules.FranchiseSales),
        CreditStatementConstants.KindSupplier => permissions.CanSeeSuppliers && permissions.CanExport(AppModules.Purchases),
        CreditStatementConstants.KindStaff => permissions.CanExport(AppModules.StaffSalary),
        CreditStatementConstants.KindExpense => permissions.CanExport(AppModules.Expenses),
        _ => false,
    };

    public static string TypeLabel(string kind, IPermissionService permissions) => kind switch
    {
        CreditStatementConstants.KindCustomer => CreditStatementConstants.CustomerType,
        CreditStatementConstants.KindFranchise => permissions.IsCentralUser
            ? CreditStatementConstants.FranchiseType : CreditStatementConstants.HeadOfficeType,
        CreditStatementConstants.KindSupplier => CreditStatementConstants.SupplierType,
        CreditStatementConstants.KindStaff => CreditStatementConstants.StaffType,
        CreditStatementConstants.KindExpense => CreditStatementConstants.ExpenseType,
        _ => kind,
    };

    // ═══ Row buttons ════════════════════════════════════════════
    public static string SettleLabel(CreditStatementRow row) =>
        row.IsPayable ? CreditStatementConstants.PayLabel
        : row.Kind == CreditStatementConstants.KindExpense ? CreditStatementConstants.RefundLabel
        : CreditStatementConstants.ReceiveLabel;

    public static bool CanSettle(CreditStatementRow row, IPermissionService permissions)
    {
        if (!row.CanSettle || row.ViewOnly || row.Outstanding <= CreditStatementConstants.MoneyEpsilon) return false;
        return (row.Kind, row.IsReceivable) switch
        {
            (CreditStatementConstants.KindCustomer, true) =>
                row.Key.StartsWith(CreditStatementConstants.WarehouseKeyPrefix, StringComparison.Ordinal)
                    ? permissions.CanUseWarehouseModule(AppModules.WarehouseSales, PermissionAction.Update)
                    : permissions.CanUpdate(AppModules.Sales),
            (CreditStatementConstants.KindFranchise, true) =>
                permissions.IsCentralUser && permissions.CanUpdate(AppModules.FranchiseSales),
            (CreditStatementConstants.KindSupplier, false) =>
                permissions.CanSeeSuppliers && permissions.CanUpdate(AppModules.Parties),
            (CreditStatementConstants.KindStaff, _) => permissions.CanUpdate(AppModules.StaffSalary),
            (CreditStatementConstants.KindExpense, _) => permissions.CanCreate(AppModules.Expenses),
            _ => false,
        };
    }

    public static bool CanViewStatement(CreditStatementRow row, IPermissionService permissions) => row.Kind switch
    {
        CreditStatementConstants.KindCustomer => !string.IsNullOrWhiteSpace(row.PartyId) && permissions.CanRead(AppModules.Parties),
        CreditStatementConstants.KindSupplier => permissions.CanSeeSuppliers && permissions.CanRead(AppModules.Parties),
        CreditStatementConstants.KindFranchise => permissions.CanRead(AppModules.FranchiseSales),
        CreditStatementConstants.KindExpense => permissions.CanRead(AppModules.Expenses),
        _ => false,
    };

    // ═══ Receive / Pay ══════════════════════════════════════════
    /// <summary>The window to settle this account; null when the action is not allowed or nothing is left to settle.</summary>
    public async Task<CreditWindowRequest?> BuildSettleAsync(CreditStatementRow row, string? scope, string? storeId)
    {
        if (!CanSettle(row, _permissions)) return null;
        return row.Kind switch
        {
            CreditStatementConstants.KindCustomer => await CustomerReceiveAsync(row, scope, storeId),
            CreditStatementConstants.KindFranchise => await BranchReceiveAsync(row),
            CreditStatementConstants.KindSupplier => await SupplierPayAsync(row),
            CreditStatementConstants.KindStaff => await StaffSettleAsync(row),
            CreditStatementConstants.KindExpense => new ExpenseSettleRequest(
                _expenses, _cashBank, await ExpenseAccountAsync(row), row.IsReceivable),
            _ => null,
        };
    }

    private async Task<CreditWindowRequest?> CustomerReceiveAsync(CreditStatementRow row, string? scope, string? storeId)
    {
        // Fresh figure: the list may be minutes old and the server rejects an over-payment.
        var account = (await _statement.GetAccountAsync(
            new CreditAccountQuery(row.Kind, row.AccountId, row.Direction, scope, storeId))).Account;
        if (account.Outstanding <= CreditStatementConstants.MoneyEpsilon)
        {
            DialogService.Info(CreditStatementConstants.NothingOutstandingMessage, CreditStatementConstants.Title);
            return null;
        }

        var received = account.Settled ?? 0m;
        var bill = new SaleDetail
        {
            Id = row.AccountId,
            BillNo = row.Name,
            StoreId = row.StoreId ?? string.Empty,
            Customer = new SaleCustomerNested { Name = row.Name, Mobile = row.Mobile ?? string.Empty },
            Summary = new SaleSummaryNested
            {
                GrandTotal = received + account.Outstanding,
                FinalAmount = received + account.Outstanding,
            },
            PaidAmount = received,
        };
        var key = row.AccountId;
        var storeOfBills = string.IsNullOrWhiteSpace(row.StoreId) ? null : row.StoreId;
        var settlement = new SaleSettlementViewModel(
            async request =>
            {
                var response = await _statement.ReceiveFromCustomerAsync(key, request);
                return (response.Success, response.Message);
            },
            _cashBank, bill, storeOfBills,
            // The receipt must go to the bills' store account or a business-level one.
            a => string.IsNullOrEmpty(a.ScopeStoreId) || a.ScopeStoreId == storeOfBills)
        {
            OutstandingCaption = CreditStatementConstants.CustomerOutstandingCaption,
            TotalCaption = CreditStatementConstants.CustomerTotalCaption,
            PaidCaption = CreditStatementConstants.CustomerPaidCaption,
        };
        return new SettlementWindowRequest(settlement, CreditStatementConstants.ReceiveCustomerTitle + row.Name);
    }

    private async Task<CreditWindowRequest?> BranchReceiveAsync(CreditStatementRow row)
    {
        var year = await ReceiveYearAsync(row);
        return new BranchReceiveRequest(new BranchReceiveViewModel(_franchise, _cashBank, Branch(row), year?.Id));
    }

    /// <summary>
    /// The branch account and its receipt work inside one financial year (the old balance belongs to every year),
    /// so money is taken against the OLDEST year that still has an unpaid bill: the amount the window shows is then
    /// exactly what the server accepts. Null = the current year (the server's default).
    /// </summary>
    private async Task<FinancialYear?> ReceiveYearAsync(CreditStatementRow row)
    {
        var years = (await _financialYears.GetAllAsync()).OrderBy(y => y.StartDate).ToList();
        var current = years.FirstOrDefault(y => y.IsCurrent) ?? years.LastOrDefault();
        foreach (var year in years.Where(y => current != null && y.StartDate < current.StartDate))
        {
            var account = await _franchise.GetBranchAccountAsync(row.AccountId, year.Id);
            if (!account.OutstandingBills.Any(b => b.Id != CreditStatementConstants.OldBalanceBillId && b.Due > 0m)) continue;
            DialogService.Info(string.Format(CreditStatementConstants.EarlierYearMessage, year.Name), CreditStatementConstants.Title);
            return year;
        }
        return current;
    }

    private async Task<CreditWindowRequest?> SupplierPayAsync(CreditStatementRow row)
    {
        var settlement = await PartySettlementBuilder.BuildAsync(_parties, _cashBank, _auth, row.AccountId);
        return settlement == null ? null : new SettlementWindowRequest(settlement, CreditStatementConstants.PaySupplierTitle);
    }

    private async Task<CreditWindowRequest?> StaffSettleAsync(CreditStatementRow row)
    {
        var balance = (await _staff.GetBalancesAsync(onlyOpen: true)).FirstOrDefault(s => s.StaffId == row.AccountId);
        if (balance == null)
        {
            DialogService.Info(CreditStatementConstants.NothingOutstandingMessage, CreditStatementConstants.Title);
            return null;
        }
        return new StaffSettleRequest(_staff, _cashBank, balance, row.IsReceivable);
    }

    // ═══ Statement ══════════════════════════════════════════════
    public async Task<CreditWindowRequest?> BuildStatementAsync(CreditStatementRow row)
    {
        if (!CanViewStatement(row, _permissions)) return null;
        var mobile = row.Mobile ?? string.Empty;
        return row.Kind switch
        {
            CreditStatementConstants.KindCustomer => new PartyStatementRequest(
                row.PartyId!, row.Name, mobile, false, CreditStatementConstants.CustomerStatementTitle + row.Name),
            CreditStatementConstants.KindSupplier => new PartyStatementRequest(
                row.AccountId, row.Name, mobile, true, CreditStatementConstants.SupplierStatementTitle + row.Name),
            CreditStatementConstants.KindFranchise => new BranchStatementRequest(new BranchStatementViewModel(
                _franchise, _exporter, _permissions, _auth, Branch(row), financialYearId: null)),
            CreditStatementConstants.KindExpense => new ExpenseStatementRequest(
                _expenses, _cashBank, await ExpenseAccountAsync(row),
                _permissions.CanCreate(AppModules.Expenses), _permissions.CanDelete(AppModules.Expenses)),
            _ => null,
        };
    }

    private static FranchiseBranchAccount Branch(CreditStatementRow row) =>
        new() { StoreId = row.AccountId, StoreName = row.Name, Outstanding = row.Outstanding };

    private async Task<ExpenseAccount> ExpenseAccountAsync(CreditStatementRow row) =>
        await _expenses.GetAccountAsync(row.AccountId)
        ?? throw new InvalidOperationException("The expense account could not be loaded.");
}
