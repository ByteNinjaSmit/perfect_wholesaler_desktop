using System.Globalization;
using POS.Client.Constants;
using POS.Client.DTOs;

namespace POS.Client.Services.Export;

/// <summary>
/// Pure builder of the GSTR-1 CSV files the GST offline tool imports: dd-MMM-yyyy dates, place of
/// supply as "NN-State Name", invariant numeric amounts and rates. Rows come from every page of the
/// table, never just the screen page.
/// </summary>
public static class GstOfflineCsv
{
    private const string MoneyFormat = "F2";
    private const string RateFormat = "0.##";
    private const string PosSeparator = "-";

    /// <summary>"2026-11-05" -> "05-Nov-2026". Unparseable text is returned unchanged.</summary>
    public static string FormatDate(string? serverDay)
    {
        if (string.IsNullOrWhiteSpace(serverDay)) return string.Empty;
        var text = serverDay.Trim();
        var day = text.Length >= GstApiLimits.ServerDateFormat.Length ? text[..GstApiLimits.ServerDateFormat.Length] : text;
        return DateTime.TryParseExact(day, GstApiLimits.ServerDateFormat, CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var parsed)
            ? parsed.ToString(GstApiLimits.OfflineDateFormat, CultureInfo.InvariantCulture)
            : text;
    }

    /// <summary>("27", "Maharashtra") -> "27-Maharashtra"; a code without a name stays the bare code.</summary>
    public static string FormatPos(string? code, string? name)
    {
        var c = code?.Trim() ?? string.Empty;
        var n = name?.Trim() ?? string.Empty;
        if (c.Length == 0) return n;
        if (n.Length == 0 || c.Contains(PosSeparator)) return c;
        return c + PosSeparator + n;
    }

    public static string FormatMoney(decimal value) => value.ToString(MoneyFormat, CultureInfo.InvariantCulture);

    /// <summary>Numeric tax rate without a percent sign: 18, 2.5, 0.</summary>
    public static string FormatRate(decimal value) => value.ToString(RateFormat, CultureInfo.InvariantCulture);

    /// <summary>CSV bytes (UTF-8 BOM) for one table; unknown table keys yield an empty array.</summary>
    public static byte[] Build(string tableKey, IEnumerable<object> rows)
    {
        var list = rows.ToList();
        return tableKey switch
        {
            GstTableKeys.B2b => CsvWriter.Write(B2bHeaders, list.OfType<GstB2bRow>(), B2bCells),
            GstTableKeys.B2cl => CsvWriter.Write(B2clHeaders, list.OfType<GstB2clRow>(), B2clCells),
            GstTableKeys.B2cs => CsvWriter.Write(B2csHeaders, list.OfType<GstB2csRow>(), B2csCells),
            GstTableKeys.Cdnr => CsvWriter.Write(CdnrHeaders, list.OfType<GstCdnrRow>(), CdnrCells),
            GstTableKeys.Cdnur => CsvWriter.Write(CdnurHeaders, list.OfType<GstCdnurRow>(), CdnurCells),
            GstTableKeys.Nil => CsvWriter.Write(NilHeaders, list.OfType<GstNilRow>(), NilCells),
            GstTableKeys.Docs => CsvWriter.Write(DocsHeaders, list.OfType<DocsIssuedRow>(), DocsCells),
            _ => Array.Empty<byte>(),
        };
    }

    private static readonly string[] B2bHeaders = { "GSTIN/UIN of Recipient", "Receiver Name", "Invoice Number", "Invoice date", "Invoice Value", "Place Of Supply", "Reverse Charge", "Applicable % of Tax Rate", "Invoice Type", "E-Commerce GSTIN", "Rate", "Taxable Value", "Cess Amount" };
    private static readonly string[] B2clHeaders = { "Invoice Number", "Invoice date", "Invoice Value", "Place Of Supply", "Applicable % of Tax Rate", "Rate", "Taxable Value", "Cess Amount", "E-Commerce GSTIN" };
    private static readonly string[] B2csHeaders = { "Type", "Place Of Supply", "Applicable % of Tax Rate", "Rate", "Taxable Value", "Cess Amount", "E-Commerce GSTIN" };
    private static readonly string[] CdnrHeaders = { "GSTIN/UIN of Recipient", "Receiver Name", "Note Number", "Note Date", "Note Type", "Place Of Supply", "Reverse Charge", "Note Supply Type", "Note Value", "Applicable % of Tax Rate", "Rate", "Taxable Value", "Cess Amount" };
    private static readonly string[] CdnurHeaders = { "UR Type", "Note Number", "Note Date", "Note Type", "Place Of Supply", "Note Value", "Applicable % of Tax Rate", "Rate", "Taxable Value", "Cess Amount" };
    private static readonly string[] NilHeaders = { "Description", "Nil Rated Supplies", "Exempted Supplies", "Non-GST Supplies" };
    private static readonly string[] DocsHeaders = { "Nature of Document", "Sr. No. From", "Sr. No. To", "Total Number", "Cancelled", "Net Issued" };

    private static string?[] B2bCells(GstB2bRow r) => new[]
    {
        r.Ctin, r.ReceiverName, r.InvoiceNo, FormatDate(r.InvoiceDate), FormatMoney(r.InvoiceValue),
        FormatPos(r.Pos, r.PosName), r.ReverseCharge, "", r.InvoiceType, "",
        FormatRate(r.Rate), FormatMoney(r.TaxableValue), FormatMoney(r.Cess),
    };

    private static string?[] B2clCells(GstB2clRow r) => new[]
    {
        r.InvoiceNo, FormatDate(r.InvoiceDate), FormatMoney(r.InvoiceValue), FormatPos(r.Pos, r.PosName), "",
        FormatRate(r.Rate), FormatMoney(r.TaxableValue), FormatMoney(r.Cess), "",
    };

    private static string?[] B2csCells(GstB2csRow r) => new[]
    {
        r.Type, FormatPos(r.Pos, r.PosName), "", FormatRate(r.Rate), FormatMoney(r.TaxableValue), FormatMoney(r.Cess), "",
    };

    private static string?[] CdnrCells(GstCdnrRow r) => new[]
    {
        r.Ctin, r.ReceiverName, r.NoteNo, FormatDate(r.NoteDate), r.NoteType, FormatPos(r.Pos, r.PosName),
        r.ReverseCharge, r.NoteSupplyType, FormatMoney(r.NoteValue), "",
        FormatRate(r.Rate), FormatMoney(r.TaxableValue), FormatMoney(r.Cess),
    };

    private static string?[] CdnurCells(GstCdnurRow r) => new[]
    {
        r.UrType, r.NoteNo, FormatDate(r.NoteDate), r.NoteType, FormatPos(r.Pos, r.PosName), FormatMoney(r.NoteValue), "",
        FormatRate(r.Rate), FormatMoney(r.TaxableValue), FormatMoney(r.Cess),
    };

    private static string?[] NilCells(GstNilRow r) => new[]
    {
        r.Description, FormatMoney(r.NilAmount), FormatMoney(r.ExemptAmount), FormatMoney(r.NonGstAmount),
    };

    private static string?[] DocsCells(DocsIssuedRow r) => new[]
    {
        r.Nature, r.From, r.To,
        r.Totnum.ToString(CultureInfo.InvariantCulture), r.Cancel.ToString(CultureInfo.InvariantCulture),
        r.NetIssue.ToString(CultureInfo.InvariantCulture),
    };
}
