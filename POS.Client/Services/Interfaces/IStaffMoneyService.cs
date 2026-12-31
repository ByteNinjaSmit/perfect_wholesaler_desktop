using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>All money between the business and its staff (GET staff/money). A failed call throws.</summary>
public interface IStaffMoneyService
{
    Task<StaffMoneyPage> GetAsync(StaffMoneyQuery query, int page, int limit);
}
