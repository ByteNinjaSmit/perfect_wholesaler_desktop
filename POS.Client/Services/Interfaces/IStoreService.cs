using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IStoreService
{
    Task<List<Store>> GetAllAsync();
}
