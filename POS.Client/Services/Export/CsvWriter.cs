using System.Text;

namespace POS.Client.Services.Export;

/// <summary>
/// Fast, allocations-conscious CSV generator with UTF-8 BOM so Excel opens the file
/// with correct encoding (₹, Marathi/non-ASCII characters).
/// Shared across generic export and offline-tool GST CSV exports.
/// </summary>
public static class CsvWriter
{
    public static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        return value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0
            ? $"\"{value.Replace("\"", "\"\"")}\""
            : value;
    }

    public static byte[] Write(IEnumerable<string> headers, IEnumerable<IEnumerable<string?>> rows)
    {
        var sb = new StringBuilder();
        sb.Append(string.Join(",", headers.Select(Escape)));
        sb.Append("\r\n");

        foreach (var row in rows)
        {
            sb.Append(string.Join(",", row.Select(Escape)));
            sb.Append("\r\n");
        }

        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(sb.ToString());
        var bytes = new byte[preamble.Length + body.Length];
        Buffer.BlockCopy(preamble, 0, bytes, 0, preamble.Length);
        Buffer.BlockCopy(body, 0, bytes, preamble.Length, body.Length);
        return bytes;
    }

    public static byte[] Write<T>(IEnumerable<string> headers, IEnumerable<T> rows, Func<T, IEnumerable<string?>> rowSelector)
    {
        return Write(headers, rows.Select(rowSelector));
    }
}
