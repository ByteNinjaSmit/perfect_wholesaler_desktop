using System.Text.Json.Serialization;
using POS.Client.Models;

namespace POS.Client.DTOs;

// ── Business ───────────────────────────────────────────────────────────────
// PATCH /business — partial. Address/settings are full sub-objects (server merges).
public class BusinessUpdateRequest
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("gstin")]
    public string Gstin { get; set; } = string.Empty;

    [JsonPropertyName("phone")]
    public string Phone { get; set; } = string.Empty;

    [JsonPropertyName("email")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string? Email { get; set; }

    [JsonPropertyName("address")]
    public EntityAddress Address { get; set; } = new();

    [JsonPropertyName("settings")]
    public BusinessSettings Settings { get; set; } = new();

    // Public URL of the uploaded "Authorised Signatory" image; "" clears it.
    // Omitted from the payload when null so a plain profile save leaves it alone.
    [JsonPropertyName("signature")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Signature { get; set; }
}

// ── Warehouse ──────────────────────────────────────────────────────────────
public class WarehouseRequest
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("address")]
    public EntityAddress Address { get; set; } = new();

    [JsonPropertyName("contact")]
    public WarehouseContactRequest Contact { get; set; } = new();
}

// Email must be a valid email OR omitted (server zod .email()). Omit when blank.
public class WarehouseContactRequest
{
    [JsonPropertyName("phone")]
    public string Phone { get; set; } = string.Empty;

    [JsonPropertyName("email")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string? Email { get; set; }
}

// ── Store ──────────────────────────────────────────────────────────────────
public class StoreRequest
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("address")]
    public EntityAddress Address { get; set; } = new();

    [JsonPropertyName("contact")]
    public WarehouseContactRequest Contact { get; set; } = new();

    // null => central / unassigned. Server accepts null or 24-hex id.
    [JsonPropertyName("managerId")]
    public string? ManagerId { get; set; }

    // 'company' = own retail store · 'franchise' = billed at wholesale via franchise sales.
    [JsonPropertyName("storeType")]
    public string StoreType { get; set; } = "company";

    [JsonPropertyName("gstin")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Gstin { get; set; }

    // Public URL of this store's "Authorised Signatory" image; "" clears it.
    [JsonPropertyName("signature")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Signature { get; set; }
}

// ── User ───────────────────────────────────────────────────────────────────
public class UserCreateRequest
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("username")]
    public string Username { get; set; } = string.Empty;

    // Optional contact email: omitted when blank.
    [JsonPropertyName("email")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Email { get; set; }

    // Optional 10-digit mobile: omitted when blank.
    [JsonPropertyName("mobile")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Mobile { get; set; }

    [JsonPropertyName("password")]
    public string Password { get; set; } = string.Empty;

    [JsonPropertyName("roleId")]
    public string RoleId { get; set; } = string.Empty;

    // null => central user (no store scope).
    [JsonPropertyName("storeId")]
    public string? StoreId { get; set; }
}

// PATCH /users/:id — no password change here.
public class UserUpdateRequest
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    // Optional: null is omitted (server keeps the current value).
    [JsonPropertyName("username")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Username { get; set; }

    // Optional: null is omitted; "" is sent and clears the stored email.
    [JsonPropertyName("email")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Email { get; set; }

    // Optional: null is omitted; "" is sent and clears the stored mobile.
    [JsonPropertyName("mobile")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Mobile { get; set; }

    [JsonPropertyName("roleId")]
    public string RoleId { get; set; } = string.Empty;

    [JsonPropertyName("storeId")]
    public string? StoreId { get; set; }

    [JsonPropertyName("isActive")]
    public bool IsActive { get; set; } = true;
}

// POST /users/:id/reset-password — super admin only. No current password:
// the actor is an administrator, not the account owner.
public class UserPasswordResetRequest
{
    [JsonPropertyName("newPassword")]
    public string NewPassword { get; set; } = string.Empty;
}

// ── Role ───────────────────────────────────────────────────────────────────
public class RoleRequest
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    // Optional: null is omitted (server zod rejects JSON null); "" on update clears it.
    [JsonPropertyName("description")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Description { get; set; }

    [JsonPropertyName("permissions")]
    public List<ModulePermission> Permissions { get; set; } = new();
}

// Financial years are read-only on the client — they roll over automatically on
// the server (Indian calendar, 1 April). No request DTOs needed.
