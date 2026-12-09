using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Billing;

/// <summary>Which selling rate a billing mode picks for a product.</summary>
public enum SaleRatePolicy
{
    Retail,
    Wholesale,
}

/// <summary>
/// Everything that differs between the store "Sale Invoice" and the head-office "Warehouse Selling"
/// on the one billing screen (SalesView / SalesViewModel): title, rate policy, whether a cash session
/// gates billing, whether a named customer is mandatory, which accounts may receive money, and the
/// two strategies (API + location source). SalesViewModel reads this instead of branching on a mode.
/// Build instances with <see cref="SaleBillingProfiles"/>.
/// </summary>
public sealed record SaleBillingProfile
{
    public required string Mode { get; init; }
    public required string Title { get; init; }
    /// <summary>Navigation key of the screen (MainWindow / Help).</summary>
    public required string NavKey { get; init; }
    /// <summary>RBAC module that gates the screen.</summary>
    public required string ModuleKey { get; init; }

    public required SaleRatePolicy RatePolicy { get; init; }

    /// <summary>Billing needs a cash session opened today (retail). Warehouse: no gate.</summary>
    public bool UsesCashSessionGate { get; init; }
    /// <summary>A confirmed bill needs an English customer name + valid mobile (held bills exempt).</summary>
    public bool RequiresNamedCustomer { get; init; }
    /// <summary>A line with no rate is blocked client-side (wholesale rate not set).</summary>
    public bool RejectZeroRate { get; init; }
    /// <summary>The salesman box (staff incentive) is available. The warehouse API has no salesman lookup.</summary>
    public bool ShowSalesman { get; init; } = true;
    /// <summary>The Sale Return shortcut needs the Returns module (warehouse operators have none by default).</summary>
    public bool SaleReturnNeedsReturnsModule { get; init; }

    /// <summary>
    /// The on-screen deposit ("जमा रक्कम") drives the Payment &amp; Save dialog: a typed deposit becomes the paid
    /// tender, the shortfall defaults to Credit, a deposit above the bill shows as change, and the Credit
    /// checkbox pre-fills the Credit tender (Warehouse Selling). Off = legacy retail behaviour.
    /// </summary>
    public bool DepositDrivesPayment { get; init; }

    public required string BillNoFallbackPrefix { get; init; }
    public required string NoLocationMessage { get; init; }
    public required string ProductNotFoundMessage { get; init; }

    /// <summary>Restricts the Payment &amp; Save account pickers (null = every account of the scope).</summary>
    public Func<Account, bool>? AccountFilter { get; init; }

    public required ISaleBillingApi Api { get; init; }
    public required IBillingLocationSource Location { get; init; }

    public bool IsWarehouse => string.Equals(Mode, SaleBillingModes.Warehouse, StringComparison.Ordinal);
    public bool UsesWholesaleRate => RatePolicy == SaleRatePolicy.Wholesale;

    /// <summary>The mode's selling rate: wholesale for Warehouse Selling, retail otherwise. No fallback between them.</summary>
    public decimal PickRate(decimal retailRate, decimal wholesaleRate)
        => UsesWholesaleRate ? wholesaleRate : retailRate;

    /// <summary>Applies <see cref="AccountFilter"/> to a loaded account list (company-only in warehouse mode).</summary>
    public LookupResult<List<Account>> FilterAccounts(LookupResult<List<Account>> loaded)
    {
        if (AccountFilter == null) return loaded;
        return loaded with { Value = loaded.Value.Where(AccountFilter).ToList() };
    }

    /// <summary>Company-level account (no store scope) — the only accounts warehouse money may land in.</summary>
    public static bool IsCompanyAccount(Account account) => string.IsNullOrEmpty(account.ScopeStoreId);
}
