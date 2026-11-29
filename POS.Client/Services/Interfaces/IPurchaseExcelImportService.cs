using System.IO;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>Reads purchase line items from an .xlsx workbook and produces the downloadable template.</summary>
public interface IPurchaseExcelImportService
{
    /// <summary>
    /// Parses the workbook into validated rows (header mapping, number validation) WITHOUT touching
    /// the product catalogue. Rows that fail validation land in <see cref="PurchaseImportResult.Issues"/>.
    /// Throws <see cref="InvalidDataException"/> for an unreadable file or missing required columns.
    /// </summary>
    IReadOnlyList<PurchaseImportRow> Parse(Stream workbook, PurchaseImportResult result);

    /// <summary>Parses the file at <paramref name="path"/> and resolves every row to an existing product.</summary>
    Task<PurchaseImportResult> ReadAsync(string path, CancellationToken ct = default);

    /// <summary>Writes the sample workbook (header row + one example row + instructions sheet).</summary>
    void WriteTemplate(string path);
}
