using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IStaffOverviewService
{
    /// <summary>
    /// Everyone on the Staff screen. <paramref name="storeId"/>: null = every store, "null" = central.
    /// Throws with the server's message when the call fails.
    /// </summary>
    Task<StaffOverview> GetAsync(string? storeId, string status);
}
