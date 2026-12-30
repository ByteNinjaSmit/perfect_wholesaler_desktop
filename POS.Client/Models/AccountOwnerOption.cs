using POS.Client.Constants;
using POS.Client.DTOs;

namespace POS.Client.Models;

/// <summary>Who a Cash &amp; Bank account belongs to. Store users only ever see their store's accounts.</summary>
public enum AccountOwnerKind { Central, Warehouse, Store }

/// <summary>
/// One entry of the head office owner pickers: everything, central, the warehouse or one store.
/// <see cref="Kind"/> null = everything (a list filter only, never an owner).
/// </summary>
public sealed record AccountOwnerOption(AccountOwnerKind? Kind, string Name, string? StoreId = null, string? WarehouseId = null)
{
    public static readonly AccountOwnerOption All = new(null, CashEnums.OwnerAllLabel);
    public static readonly AccountOwnerOption Central = new(AccountOwnerKind.Central, CashEnums.OwnerCentralLabel);

    public static AccountOwnerOption ForStore(string id, string name) => new(AccountOwnerKind.Store, name, StoreId: id);

    public static AccountOwnerOption ForWarehouse(string id, string name) =>
        new(AccountOwnerKind.Warehouse, name, WarehouseId: id);

    public static AccountOwnerOption Of(Account account) => account.OwnerKind switch
    {
        AccountOwnerKind.Store => ForStore(account.ScopeStoreId, account.OwnerName),
        AccountOwnerKind.Warehouse => ForWarehouse(account.Warehouse!.Id, account.OwnerName),
        _ => Central,
    };

    /// <summary>Accounts and totals of this choice; a store means that store's accounts only.</summary>
    public AccountListFilter ToFilter() => Kind switch
    {
        AccountOwnerKind.Central => new AccountListFilter(Owner: CashEnums.OwnerCentral),
        AccountOwnerKind.Warehouse => new AccountListFilter(Owner: CashEnums.OwnerWarehouse),
        AccountOwnerKind.Store => new AccountListFilter(StoreId: StoreId, StrictStore: true),
        _ => new AccountListFilter(),
    };

    /// <summary>Same owner, whatever the label says.</summary>
    public bool Matches(AccountOwnerOption? other) =>
        other != null && Kind == other.Kind && StoreId == other.StoreId && WarehouseId == other.WarehouseId;

    public override string ToString() => Name;
}
