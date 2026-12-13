using System.IO;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>Reads opening stock lines from an .xlsx workbook and produces the downloadable template.</summary>
public interface IOpeningStockExcelImportService
{
    /// <summary>Parses the workbook into validated rows WITHOUT touching the product catalogue.</summary>
    IReadOnlyList<OpeningStockImportRow> Parse(Stream workbook, OpeningStockImportResult result);

    /// <summary>Parses the file and resolves every row to an existing product (barcode first, then exact name).</summary>
    Task<OpeningStockImportResult> ReadAsync(string path, CancellationToken ct = default);

    void WriteTemplate(string path);
}
