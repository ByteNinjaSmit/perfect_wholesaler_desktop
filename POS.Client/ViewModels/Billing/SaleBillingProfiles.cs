using Microsoft.Extensions.DependencyInjection;
using POS.Client.Constants;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Billing;

/// <summary>Factory of the two billing profiles. Composition lives here, not in the view model.</summary>
public static class SaleBillingProfiles
{
    /// <summary>Store Sale Invoice: retail rate, cash-session gate on, customer optional.</summary>
    public static SaleBillingProfile Retail(ISaleBillingApi api, IBillingLocationSource location) => new()
    {
        Mode                   = SaleBillingModes.Retail,
        Title                  = SaleBillingModes.RetailTitle,
        NavKey                 = SaleBillingModes.RetailNavKey,
        ModuleKey              = AppModules.Sales,
        RatePolicy             = SaleRatePolicy.Retail,
        UsesCashSessionGate    = true,
        RequiresNamedCustomer  = false,
        RejectZeroRate         = false,
        ShowSalesman           = true,
        SaleReturnNeedsReturnsModule = false,
        BillNoFallbackPrefix   = SaleBillingModes.RetailBillNoPrefix,
        NoLocationMessage      = SaleBillingModes.RetailNoLocationMessage,
        ProductNotFoundMessage = SaleBillingModes.RetailProductNotFound,
        AccountFilter          = null,
        Api                    = api,
        Location               = location,
    };

    /// <summary>
    /// Head-office Warehouse Selling: wholesale rate, no cash gate, English name + mobile mandatory,
    /// zero rate rejected, scope locked to the warehouse, company-level accounts only.
    /// </summary>
    public static SaleBillingProfile Warehouse(ISaleBillingApi api, IBillingLocationSource location) => new()
    {
        Mode                   = SaleBillingModes.Warehouse,
        Title                  = SaleBillingModes.WarehouseTitle,
        NavKey                 = SaleBillingModes.WarehouseNavKey,
        ModuleKey              = AppModules.WarehouseSales,
        RatePolicy             = SaleRatePolicy.Wholesale,
        UsesCashSessionGate    = false,
        RequiresNamedCustomer  = true,
        RejectZeroRate         = true,
        ShowSalesman           = false,
        SaleReturnNeedsReturnsModule = true,
        DepositDrivesPayment   = true,
        BillNoFallbackPrefix   = SaleBillingModes.WarehouseBillNoPrefix,
        NoLocationMessage      = SaleBillingModes.WarehouseNoLocationMessage,
        ProductNotFoundMessage = SaleBillingModes.WarehouseProductNotFound,
        AccountFilter          = SaleBillingProfile.IsCompanyAccount,
        Api                    = api,
        Location               = location,
    };

    // ── DI composition ──────────────────────────────────────────────

    public static SaleBillingProfile Retail(IServiceProvider sp) => Retail(
        sp.GetRequiredService<ISalesService>(),
        ActivatorUtilities.CreateInstance<StoreLocationSource>(sp));

    public static SaleBillingProfile Warehouse(IServiceProvider sp)
    {
        var api = sp.GetRequiredService<IWarehouseSalesService>();
        return Warehouse(api, ActivatorUtilities.CreateInstance<WarehouseLocationSource>(sp, api));
    }
}
