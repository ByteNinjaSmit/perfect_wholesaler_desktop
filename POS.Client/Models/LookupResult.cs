namespace POS.Client.Models;

/// <summary>
/// A billing lookup value plus where it came from: live server (<see cref="FromCache"/> false)
/// or the offline cache (true, with the time the cached copy was saved).
/// </summary>
public sealed record LookupResult<T>(T Value, bool FromCache, DateTime? CachedAtUtc);
