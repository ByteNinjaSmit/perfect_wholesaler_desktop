namespace POS.Client.ViewModels.Staffing;
/// <summary>Store and search text of the Staff screen; they apply to every tab.</summary>
public sealed record StaffHubFilter(string? StoreId, string Search);
/// <summary>One tab of the Staff screen.</summary>
public interface IStaffHubTab
{
    /// <summary>The tab became visible, or the store / search changed while it is visible.</summary>
    Task ShowAsync(StaffHubFilter filter);
    Task RefreshAsync();
    /// <summary>Something was saved here that other tabs show too.</summary>
    event Action? Changed;
}
