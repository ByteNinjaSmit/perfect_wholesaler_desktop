using Microsoft.Extensions.Configuration;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Helpers;

/// <summary>
/// One key builder for per-device memory (firm selection) and the offline billing
/// cache: <c>{apiHost}|{username}|{role}|{storeId or -}</c>, lower-cased. The API
/// host keeps dev and prod data apart; user + role + store keep users apart.
/// </summary>
public static class UserScopeKey
{
    public const string ApiBaseUrlSetting = "ApiSettings:BaseUrl";

    /// <summary>Empty when nobody is signed in (callers then skip read / write).</summary>
    public static string For(UserInfo? user, string? apiHost)
    {
        if (user == null || string.IsNullOrWhiteSpace(user.Username)) return string.Empty;
        var store = string.IsNullOrWhiteSpace(user.StoreId) ? "-" : user.StoreId.Trim();
        return $"{ApiHostOf(apiHost)}|{user.Username.Trim()}|{user.Role?.Trim()}|{store}".ToLowerInvariant();
    }

    /// <summary>"https://api.x.in/api/v1/" → "api.x.in/api/v1"; anything unparsable is used as-is.</summary>
    public static string ApiHostOf(string? baseUrl)
    {
        if (string.IsNullOrWhiteSpace(baseUrl)) return "-";
        return Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out var uri)
            ? (uri.Authority + uri.AbsolutePath).TrimEnd('/')
            : baseUrl.Trim().TrimEnd('/');
    }
}

/// <summary>Current user's <see cref="UserScopeKey"/> (resolved per call — users can switch).</summary>
public interface IUserScopeKeyProvider
{
    string Current { get; }
}

public sealed class UserScopeKeyProvider : IUserScopeKeyProvider
{
    private readonly IAuthService _auth;
    private readonly string? _apiBaseUrl;

    public UserScopeKeyProvider(IAuthService auth, IConfiguration config)
    {
        _auth = auth;
        _apiBaseUrl = config[UserScopeKey.ApiBaseUrlSetting];
    }

    public string Current => UserScopeKey.For(_auth.CurrentUser, _apiBaseUrl);
}
