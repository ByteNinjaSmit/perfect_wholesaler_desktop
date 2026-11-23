namespace POS.Client.Models.Labels;

/// <summary>Page margins for sheet printing in millimetres.</summary>
public sealed record LabelPageMargins(double Top = 2.0, double Left = 0.0, double Right = 0.0, double Bottom = 2.0)
{
    public LabelPageMargins() : this(2.0, 0.0, 0.0, 2.0) { }
}
