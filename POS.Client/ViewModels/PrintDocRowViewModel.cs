using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Constants;
using POS.Client.Helpers;

namespace POS.Client.ViewModels;

/// <summary>One document's row in Settings ▸ Printer Settings.</summary>
public partial class PrintDocRowViewModel : ObservableObject
{
    public const string DefaultChoice = "Default";
    public const string PrintChoice = "Print";
    public const string PdfChoice = "Save PDF";
    public const string OnChoice = "On";
    public const string OffChoice = "Off";
    /// <summary>Shown for documents that never open the Windows print window.</summary>
    public const string AlwaysChoice = "Always";

    private readonly PrintDocEntry _entry;
    private readonly bool? _savedDirect;

    public PrintDocRowViewModel(PrintDocEntry entry, DocPrintProfile? saved, IReadOnlyList<string> printers, string paper)
    {
        _entry = entry;
        _savedDirect = saved?.DirectPrint;
        Paper = paper;

        var name = saved?.PrinterName?.Trim();
        var options = new List<string> { DefaultChoice };
        options.AddRange(printers);
        // A saved printer that is unplugged / removed stays listed, so Save does not silently forget it.
        if (!string.IsNullOrEmpty(name) && !options.Contains(name, StringComparer.OrdinalIgnoreCase)) options.Add(name);
        PrinterOptions = options;
        _selectedPrinter = string.IsNullOrEmpty(name)
            ? DefaultChoice
            : options.First(o => string.Equals(o, name, StringComparison.OrdinalIgnoreCase));

        _selectedOutput = saved?.Output switch
        {
            PrintOutputModes.Print => PrintChoice,
            PrintOutputModes.Pdf => PdfChoice,
            _ => DefaultChoice,
        };

        DirectOptions = entry.CanChooseDirect ? new[] { DefaultChoice, OnChoice, OffChoice } : new[] { AlwaysChoice };
        _selectedDirect = !entry.CanChooseDirect ? AlwaysChoice
            : _savedDirect switch { true => OnChoice, false => OffChoice, _ => DefaultChoice };
    }

    public string Key => _entry.Key;
    public string Label => _entry.Label;
    public string Paper { get; }
    public string? TestKind => _entry.TestKind;
    public bool HasTest => _entry.TestKind != null;
    public bool CanChooseDirect => _entry.CanChooseDirect;
    public IReadOnlyList<string> PrinterOptions { get; }
    public IReadOnlyList<string> OutputOptions { get; } = new[] { DefaultChoice, PrintChoice, PdfChoice };
    public IReadOnlyList<string> DirectOptions { get; }

    [ObservableProperty] private string _selectedPrinter;
    [ObservableProperty] private string _selectedOutput;
    [ObservableProperty] private string _selectedDirect;

    public DocPrintProfile ToProfile() => new()
    {
        PrinterName = SelectedPrinter == DefaultChoice ? null : SelectedPrinter,
        Output = SelectedOutput switch
        {
            PrintChoice => PrintOutputModes.Print,
            PdfChoice => PrintOutputModes.Pdf,
            _ => null,
        },
        DirectPrint = !CanChooseDirect ? _savedDirect
            : SelectedDirect switch { OnChoice => true, OffChoice => false, _ => null },
    };
}

public sealed record PrintDocGroupViewModel(string Title, IReadOnlyList<PrintDocRowViewModel> Rows);
