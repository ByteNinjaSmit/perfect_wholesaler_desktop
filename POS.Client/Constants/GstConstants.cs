namespace POS.Client.Constants;

/// <summary>Table names accepted by the server's GST GSTR-1 table endpoints (validation.ts GST_TABLES).</summary>
public static class GstTableKeys
{
    public const string B2b = "b2b";
    public const string B2cl = "b2cl";
    public const string B2cs = "b2cs";
    public const string Cdnr = "cdnr";
    public const string Cdnur = "cdnur";

    /// <summary>The Nil / Exempt table. The server enum and the summary key are both "nil" (never "exemp").</summary>
    public const string Nil = "nil";

    public const string Docs = "docs";

    /// <summary>Screen order of the GSTR-1 tables with their labels.</summary>
    public static readonly IReadOnlyList<(string Key, string Label)> Options = new (string, string)[]
    {
        (B2b, "B2B (Taxable invoices to registered persons)"),
        (B2cl, "B2CL (Large invoices > ₹1L inter-state)"),
        (B2cs, "B2CS (Other unregistered supplies)"),
        (Cdnr, "CDNR (Credit/Debit notes to registered)"),
        (Cdnur, "CDNUR (Credit/Debit notes to unregistered)"),
        (Nil, "Nil / Exempt (Table 8)"),
        (Docs, "Docs Issued (Table 13)"),
    };
}

/// <summary>Limits and formats of the GST API / offline-tool files.</summary>
public static class GstApiLimits
{
    /// <summary>Server GST_PAGE_MAX_LIMIT; a larger <c>limit</c> returns 400.</summary>
    public const int MaxPageLimit = 100;

    /// <summary>Safety cap when paging through every warning of a period.</summary>
    public const int MaxWarningRows = 5_000;

    /// <summary>Date format of the GST offline tool (e.g. 05-Nov-2026).</summary>
    public const string OfflineDateFormat = "dd-MMM-yyyy";

    /// <summary>Format of the server's day strings (IST yyyy-MM-dd).</summary>
    public const string ServerDateFormat = "yyyy-MM-dd";

    public static int ClampLimit(int limit) => Math.Clamp(limit, 1, MaxPageLimit);
}
