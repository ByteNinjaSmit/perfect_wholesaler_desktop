using System.IO;
using System.Text.Json;

namespace POS.Client.Helpers;

/// <summary>Values of <see cref="DocPrintProfile.Output"/>; null means "use the Default".</summary>
public static class PrintOutputModes
{
    public const string Print = "print";
    public const string Pdf = "pdf";
}

/// <summary>One document's own choices. A null field means "use the Default row".</summary>
public sealed class DocPrintProfile
{
    public string? PrinterName { get; set; }
    public string? Output { get; set; }
    public bool? DirectPrint { get; set; }

    public bool IsEmpty() => string.IsNullOrWhiteSpace(PrinterName) && string.IsNullOrWhiteSpace(Output) && DirectPrint == null;
}

/// <summary>The "Default" row.</summary>
public sealed record PrintDefaults(string PrinterName, string A4PrinterName, bool AlwaysSavePdf, bool DirectPrint);

/// <param name="PrinterName">Printer for this job (blank = Windows default).</param>
/// <param name="A4PrinterName">Explicit A4 choice for this job (blank = pick automatically).</param>
/// <param name="ForceDirect">The document's own row says "print directly": no Windows print window.</param>
public sealed record EffectivePrintProfile(
    string PrinterName,
    string A4PrinterName,
    bool SaveAsPdf,
    bool DirectPrint,
    bool ForceDirect);

public static class PrintProfileResolver
{
    /// <param name="forcePdf">Environment override: wins over every setting.</param>
    /// <param name="installed">Installed printers; a document printer not in this list is ignored. Null = not checked.</param>
    public static EffectivePrintProfile Resolve(PrintDefaults defaults, DocPrintProfile? doc, PrintPaper paper,
        bool forcePdf = false, IReadOnlyCollection<string>? installed = null)
    {
        var own = doc?.PrinterName?.Trim();
        if (string.IsNullOrEmpty(own) || (installed != null && !installed.Contains(own, StringComparer.OrdinalIgnoreCase)))
            own = null;

        var printer = own ?? (paper == PrintPaper.A4 && !string.IsNullOrWhiteSpace(defaults.A4PrinterName)
            ? defaults.A4PrinterName
            : defaults.PrinterName);

        var saveAsPdf = forcePdf || doc?.Output switch
        {
            PrintOutputModes.Pdf => true,
            PrintOutputModes.Print => false,
            _ => defaults.AlwaysSavePdf,
        };

        return new EffectivePrintProfile(
            printer,
            own ?? defaults.A4PrinterName,
            saveAsPdf,
            doc?.DirectPrint ?? defaults.DirectPrint,
            doc?.DirectPrint == true);
    }
}

/// <summary>
/// Layout of %AppData%\PerfectWholesaler\print-settings.json. Version 1 files have only the top-level
/// fields (the Default row); older apps ignore <see cref="Documents"/>, so downgrading is safe.
/// </summary>
public sealed class PrintSettingsFile
{
    public const int CurrentVersion = 2;

    public int Version { get; set; }
    public string? PrinterName { get; set; }
    public string? A4PrinterName { get; set; }
    public string? PdfFolder { get; set; }
    public bool AlwaysSavePdf { get; set; }
    public bool? DirectPrint { get; set; }
    public Dictionary<string, DocPrintProfile>? Documents { get; set; }

    /// <summary>Null when the file is missing or unreadable.</summary>
    public static PrintSettingsFile? Read(string path)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<PrintSettingsFile>(File.ReadAllText(path)) : null;
        }
        catch { return null; }
    }

    /// <summary>Writes a temp file first, so a crash never leaves half a settings file.</summary>
    public void Write(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this));
        File.Move(temp, path, overwrite: true);
    }
}
