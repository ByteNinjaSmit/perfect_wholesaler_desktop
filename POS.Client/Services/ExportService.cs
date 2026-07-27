using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary>
/// Generic export client. The server only ever returns plain JSON
/// (columns + rows) — this service is where that data actually becomes a
/// CSV or a real .xlsx workbook, entirely on the desktop side. Keeping
/// formatting off the server avoids holding a long request open for a large
/// export (the prior streamed-file design could exceed the HttpClient's
/// configured timeout on bigger result sets).
/// </summary>
public class ExportService : IExportService
{
    private readonly HttpClient _http;

    public ExportService(IHttpClientFactory factory) => _http = factory.CreateClient("POS");

    public async Task<List<ExportFieldOption>> GetFieldsAsync(string module)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<List<ExportFieldOption>>>(
            $"export/{Uri.EscapeDataString(module)}/fields");
        return resp?.Data ?? new List<ExportFieldOption>();
    }

    public async Task<ExportResult> ExportAsync(
        string module,
        List<string> fields,
        Dictionary<string, string?> filters,
        string format,
        string? financialYearId)
    {
        var cleanFilters = filters
            .Where(kv => !string.IsNullOrWhiteSpace(kv.Value))
            .ToDictionary(kv => kv.Key, kv => kv.Value);

        using var req = new HttpRequestMessage(HttpMethod.Post, $"export/{Uri.EscapeDataString(module)}")
        {
            Content = JsonContent.Create(new { fields, filters = cleanFilters }),
        };
        if (!string.IsNullOrWhiteSpace(financialYearId))
            req.Headers.TryAddWithoutValidation(ReportHttp.FinancialYearHeader, financialYearId);

        using var resp = await _http.SendAsync(req);

        if (!resp.IsSuccessStatusCode)
        {
            string message = $"Server returned {(int)resp.StatusCode}.";
            try
            {
                var err = await resp.Content.ReadFromJsonAsync<ApiResponse<object>>();
                if (!string.IsNullOrWhiteSpace(err?.Message)) message = err!.Message;
            }
            catch { /* non-JSON error body */ }
            return new ExportResult { Success = false, Message = message };
        }

        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<ExportDataResult>>();
        var data = parsed?.Data;
        if (data == null || data.Columns.Count == 0)
        {
            return new ExportResult { Success = false, Message = "No data returned for export." };
        }

        var ext = format == "xlsx" ? "xlsx" : "csv";
        var fileName = $"{module}-export-{DateTime.Now:yyyyMMdd-HHmmss}.{ext}";
        var bytes = format == "xlsx" ? BuildXlsx(data) : BuildCsv(data);

        return new ExportResult { Success = true, Bytes = bytes, FileName = fileName };
    }

    private static byte[] BuildCsv(ExportDataResult data)
    {
        var sb = new StringBuilder();
        sb.Append(string.Join(",", data.Columns.Select(c => CsvEscape(c.Label))));
        sb.Append("\r\n");

        foreach (var row in data.Rows)
        {
            sb.Append(string.Join(",", data.Columns.Select(c => CsvEscape(CellText(row, c.Key)))));
            sb.Append("\r\n");
        }

        // UTF-8 BOM so Excel opens the CSV with correct encoding (₹, non-ASCII names) instead of mojibake.
        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(sb.ToString());
        var bytes = new byte[preamble.Length + body.Length];
        Buffer.BlockCopy(preamble, 0, bytes, 0, preamble.Length);
        Buffer.BlockCopy(body, 0, bytes, preamble.Length, body.Length);
        return bytes;
    }

    private static byte[] BuildXlsx(ExportDataResult data)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Export");

        for (var c = 0; c < data.Columns.Count; c++)
        {
            var cell = sheet.Cell(1, c + 1);
            cell.Value = data.Columns[c].Label;
            cell.Style.Font.Bold = true;
        }

        for (var r = 0; r < data.Rows.Count; r++)
        {
            var row = data.Rows[r];
            for (var c = 0; c < data.Columns.Count; c++)
            {
                var key = data.Columns[c].Key;
                var cell = sheet.Cell(r + 2, c + 1);
                if (row.TryGetValue(key, out var value)) SetCellValue(cell, value);
            }
        }

        sheet.Columns().AdjustToContents(1, Math.Min(data.Rows.Count + 1, 2000));

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    private static void SetCellValue(IXLCell cell, JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Number:
                cell.Value = value.GetDouble();
                break;
            case JsonValueKind.True:
                cell.Value = true;
                break;
            case JsonValueKind.False:
                cell.Value = false;
                break;
            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                cell.Value = string.Empty;
                break;
            default:
                cell.Value = value.GetString() ?? string.Empty;
                break;
        }
    }

    private static string CellText(Dictionary<string, JsonElement> row, string key)
    {
        if (!row.TryGetValue(key, out var value)) return string.Empty;
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? string.Empty,
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => string.Empty,
        };
    }

    private static string CsvEscape(string value) =>
        value.IndexOfAny([',', '"', '\n', '\r']) >= 0
            ? $"\"{value.Replace("\"", "\"\"")}\""
            : value;
}
