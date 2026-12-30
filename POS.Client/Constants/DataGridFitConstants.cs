namespace POS.Client.Constants;

/// <summary>Limits of the automatic column fit of every data grid.</summary>
public static class DataGridFitConstants
{
    /// <summary>Narrowest a wrapping text column is made before the horizontal scroll bar appears.</summary>
    public const double TextFloorWidth = 64;

    /// <summary>Widest a single word may hold a column; a longer one (a UPI id) is broken across lines.</summary>
    public const double WordWidthCap = 150;

    /// <summary>WPF's own minimum column width; a larger MinWidth is one a screen asked for.</summary>
    public const double DefaultColumnMinWidth = 20;

    /// <summary>Left and right padding of a fitted cell, so text does not touch the grid line.</summary>
    public const double CellSidePadding = 6;

    /// <summary>Realised rows looked at per fit.</summary>
    public const int MeasuredRowLimit = 60;

    /// <summary>Data items whose text is read per fit, so rows not on screen are not cut when scrolled to.</summary>
    public const int MeasuredItemLimit = 2000;

    /// <summary>Spare pixels on a width worked out from data (a row may be drawn semi bold).</summary>
    public const double DataTextSlack = 4;

    /// <summary>Stops a fit that keeps changing its own grid; reset by every outside change.</summary>
    public const int MaxFitsPerChange = 6;

    public const string CellTemplateKey = "FittedCellTemplate";
    public const string HeaderTextTemplateKey = "WrappingHeaderTemplate";
}
