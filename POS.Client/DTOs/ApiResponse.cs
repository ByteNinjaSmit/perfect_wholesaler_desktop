using System.Text.Json.Serialization;

namespace POS.Client.DTOs;

public class ApiResponse<T>
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    private string _message = string.Empty;

    // Reads as the server message plus any field-level details, so callers that show
    // Message never fall back to a bare "Validation failed".
    [JsonPropertyName("message")]
    public string Message
    {
        get => POS.Client.Helpers.ApiErrorFormatter.Compose(_message, Details);
        set => _message = value ?? string.Empty;
    }

    // Machine-readable error code (e.g. CASH_SESSION_OPENING_VARIANCE) on error envelopes.
    // The server's AppError handler sends it as "errorCode"; some envelopes use "code".
    [JsonPropertyName("errorCode")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ErrorCode { get; set; }

    [JsonPropertyName("code")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LegacyCode { get; set; }

    [JsonIgnore]
    public string? Code => string.IsNullOrWhiteSpace(ErrorCode) ? LegacyCode : ErrorCode;

    // "details" is a field-error array for validation failures but an object for some domain
    // errors (e.g. the book balance), so keep it raw and expose the array view separately.
    [JsonPropertyName("details")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public System.Text.Json.JsonElement? RawDetails { get; set; }

    [JsonIgnore]
    public List<ApiFieldError>? Details
    {
        get
        {
            if (RawDetails is not { ValueKind: System.Text.Json.JsonValueKind.Array } arr) return null;
            try { return System.Text.Json.JsonSerializer.Deserialize<List<ApiFieldError>>(arr.GetRawText()); }
            catch (System.Text.Json.JsonException) { return null; }
        }
    }

    [JsonPropertyName("data")]
    public T? Data { get; set; }

    public int StatusCode { get; set; }
}

/// <summary>One field-level validation error from the server's error envelope.</summary>
public class ApiFieldError
{
    [JsonPropertyName("field")]   public string? Field   { get; set; }
    [JsonPropertyName("message")] public string? Message { get; set; }
}

// Matches backend sendPaginated: { success, message, data: T[], pagination: {...} }
public class PaginatedApiResponse<T>
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;

    [JsonPropertyName("data")]
    public List<T> Data { get; set; } = new();

    [JsonPropertyName("pagination")]
    public PaginationMeta Pagination { get; set; } = new();
}

public class PaginationMeta
{
    [JsonPropertyName("page")]
    public int Page { get; set; }

    [JsonPropertyName("limit")]
    public int Limit { get; set; }

    [JsonPropertyName("total")]
    public int Total { get; set; }

    [JsonPropertyName("totalPages")]
    public int TotalPages { get; set; }

    [JsonPropertyName("hasNext")]
    public bool HasNext { get; set; }

    [JsonPropertyName("hasPrev")]
    public bool HasPrev { get; set; }
}

public class PagedResponse<T>
{
    public List<T> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / Math.Max(1, PageSize));
}

/// <summary>
/// Non-2xx API reply that keeps the server's error code and raw details, so callers can
/// react to a specific condition (e.g. ask the user to confirm) instead of only showing text.
/// </summary>
public class ApiException : System.Net.Http.HttpRequestException
{
    public string? Code { get; }
    public System.Text.Json.JsonElement? Details { get; }

    public ApiException(string message, System.Net.HttpStatusCode status, string? code, System.Text.Json.JsonElement? details)
        : base(message, null, status)
    {
        Code = code;
        Details = details;
    }

    /// <summary>Reads a numeric field from an object-shaped details payload, if present.</summary>
    public decimal? DetailNumber(string name) =>
        Details is { ValueKind: System.Text.Json.JsonValueKind.Object } d
        && d.TryGetProperty(name, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.Number
            ? v.GetDecimal() : null;
}
