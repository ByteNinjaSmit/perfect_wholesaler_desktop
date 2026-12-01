using System.Text.Json.Serialization;

namespace POS.Client.Models;

// Sent to POST /auth/login
public class LoginRequest
{
    [JsonPropertyName("username")]
    public string Username { get; set; } = string.Empty;

    [JsonPropertyName("password")]
    public string Password { get; set; } = string.Empty;
}

// Server returns from POST /auth/login: { accessToken, refreshToken }
public class TokenPair
{
    [JsonPropertyName("accessToken")]
    public string AccessToken { get; set; } = string.Empty;

    [JsonPropertyName("refreshToken")]
    public string RefreshToken { get; set; } = string.Empty;
}

// Sent to POST /auth/refresh
public class RefreshRequest
{
    [JsonPropertyName("refreshToken")]
    public string RefreshToken { get; set; } = string.Empty;
}

// Server returns from GET /auth/me/permissions
public class MeResponse
{
    [JsonPropertyName("roleName")]
    public string RoleName { get; set; } = string.Empty;

    [JsonPropertyName("store")]
    public MeStore? Store { get; set; }

    [JsonPropertyName("staff")]
    public MeStaff? Staff { get; set; }

    [JsonPropertyName("permissions")]
    public List<ModulePermission> Permissions { get; set; } = new();
}

// One row of the role permission matrix (module + CRUD flags)
public class ModulePermission
{
    [JsonPropertyName("module")]
    public string Module { get; set; } = string.Empty;

    [JsonPropertyName("create")]
    public bool Create { get; set; }

    [JsonPropertyName("read")]
    public bool Read { get; set; }

    [JsonPropertyName("update")]
    public bool Update { get; set; }

    [JsonPropertyName("delete")]
    public bool Delete { get; set; }

    [JsonPropertyName("export")]
    public bool Export { get; set; }
}

public class MeStore
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
}

public class MeStaff
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("role")]
    public string Role { get; set; } = string.Empty;

    [JsonPropertyName("storeId")]
    public string? StoreId { get; set; }
}

// Desktop-internal user info (built from MeResponse after login)
public class UserInfo
{
    public string Username { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string FirmName { get; set; } = string.Empty;
    public string? StoreId { get; set; }
    public string? StoreName { get; set; }

    // RBAC permission matrix for this user's role (module → CRUD flags).
    public List<ModulePermission> Permissions { get; set; } = new();
}

// Desktop-internal result returned by IAuthService.LoginAsync
public class AuthResponse
{
    public bool Success { get; set; }
    public string Token { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
    public UserInfo? User { get; set; }
    public string Message { get; set; } = string.Empty;
}
