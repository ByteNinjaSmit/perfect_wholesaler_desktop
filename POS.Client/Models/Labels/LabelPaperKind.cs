namespace POS.Client.Models.Labels;

/// <summary>Target paper kind for printing barcode labels.</summary>
public enum LabelPaperKind
{
    /// <summary>Sheet layout (grid of labels with margins and gaps, standard A4).</summary>
    A4,
    /// <summary>Continuous roll (one label per page, exact label WxH, for thermal label printers).</summary>
    Roll
}
