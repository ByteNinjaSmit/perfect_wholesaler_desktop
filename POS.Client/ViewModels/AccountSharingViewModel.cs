using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Constants;
using POS.Client.Models;

namespace POS.Client.ViewModels;

/// <summary>One store of the "Stores that also use this account" tick list.</summary>
public partial class StoreShareOption : ObservableObject
{
    public StoreShareOption(string storeId, string name, bool isShared)
    {
        StoreId = storeId;
        Name = name;
        _isShared = isShared;
    }

    public string StoreId { get; }
    public string Name { get; }
    [ObservableProperty] private bool _isShared;
}

/// <summary>
/// The sharing part of the account window, for head office users: a central or warehouse bank / UPI account may be
/// opened to some stores, and a store's cash drawer may be used by head office and the warehouse too.
/// </summary>
public partial class AccountSharingViewModel : ObservableObject
{
    private readonly bool _isHeadOffice;

    // The store whose drawer is shared now (null = not shared) and the store the tick box currently speaks of.
    private string? _sharedDrawerStoreId;
    private string? _ownerStoreId;
    private bool _isInactive;

    [ObservableProperty] private bool _isOffered;
    [ObservableProperty] private bool _isDrawerOffered;
    [ObservableProperty] private bool _usedByHeadOffice;

    public ObservableCollection<StoreShareOption> Stores { get; } = new();

    public AccountSharingViewModel(bool isHeadOffice) => _isHeadOffice = isHeadOffice;

    /// <summary>
    /// The stores of the owner list, ticked as the account is shared now. A shared store missing from the list
    /// (not loaded, inactive) stays on it, so saving never drops it by accident.
    /// </summary>
    public void Load(IEnumerable<AccountOwnerOption> owners, Account? account)
    {
        _sharedDrawerStoreId = account?.UsedByHeadOffice == true ? account.ScopeStoreId : null;
        _ownerStoreId = null;
        _isInactive = account?.IsActive == false;
        UsedByHeadOffice = false;

        Stores.Clear();
        foreach (var owner in owners.Where(o => o.Kind == AccountOwnerKind.Store && !string.IsNullOrEmpty(o.StoreId)))
            Stores.Add(new StoreShareOption(owner.StoreId!, owner.Name, account?.IsSharedWithStore(owner.StoreId) == true));

        foreach (var shared in account?.SharedStores ?? new List<PopulatedRef>())
        {
            if (Stores.Any(s => s.StoreId == shared.Id)) continue;
            var name = string.IsNullOrWhiteSpace(shared.Name) ? CashEnums.UnnamedStoreLabel : shared.Name;
            Stores.Add(new StoreShareOption(shared.Id, name, true));
        }
    }

    public void Update(AccountOwnerKind? owner, string accountType, string? ownerStoreId = null)
    {
        IsOffered = _isHeadOffice
            && owner is AccountOwnerKind.Central or AccountOwnerKind.Warehouse
            && accountType is CashEnums.AccountBank or CashEnums.AccountUpi;
        IsDrawerOffered = _isHeadOffice && !_isInactive
            && owner == AccountOwnerKind.Store && !string.IsNullOrEmpty(ownerStoreId)
            && accountType == CashEnums.AccountCash;

        // The tick never follows the account to another store's drawer.
        if (ownerStoreId == _ownerStoreId) return;
        _ownerStoreId = ownerStoreId;
        UsedByHeadOffice = ownerStoreId != null && ownerStoreId == _sharedDrawerStoreId;
    }

    /// <summary>The ticked stores (empty = shared with none); null when sharing does not apply, so nothing is sent.</summary>
    public List<string>? RequestValue() =>
        IsOffered ? Stores.Where(s => s.IsShared).Select(s => s.StoreId).ToList() : null;

    /// <summary>The tick box; null when it is not shown, so nothing is sent.</summary>
    public bool? DrawerRequestValue() => IsDrawerOffered ? UsedByHeadOffice : null;
}
