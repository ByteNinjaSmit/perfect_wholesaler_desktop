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
}

// ── User ───────────────────────────────────────────────────────────────────
public class UserCreateRequest
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("email")]
    public string Email { get; set; } = string.Empty;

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

    [JsonPropertyName("email")]
    public string Email { get; set; } = string.Empty;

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

    [JsonPropertyName("permissions")]
    public List<ModulePermission> Permissions { get; set; } = new();
}

// ── Financial Year ─────────────────────────────────────────────────────────
public class FinancialYearRequest
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    // ISO date strings (server zod expects non-empty strings → Date).
    [JsonPropertyName("startDate")]
    public string StartDate { get; set; } = string.Empty;

    [JsonPropertyName("endDate")]
    public string EndDate { get; set; } = string.Empty;
}

public class CloseFinancialYearRequest
{
    [JsonPropertyName("confirm")]
    public bool Confirm { get; set; } = true;
}
