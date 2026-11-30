using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>Header quick-search: one call returns products, customers, sales and purchases (GET /search).</summary>
public interface IGlobalSearchService
{
    /// <summary>Searches every section for <paramref name="query"/>, at most <paramref name="limit"/> hits per section.</summary>
    Task<GlobalSearchResponse> SearchAsync(string query, int limit, CancellationToken ct = default);
}
