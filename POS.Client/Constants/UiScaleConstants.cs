namespace POS.Client.Constants;

/// <summary>Limits of the "make the screen bigger / smaller" setting.</summary>
public static class UiScaleConstants
{
    public const int MinPercent = 60;
    public const int MaxPercent = 150;
    public const int StepPercent = 10;
    public const int DefaultPercent = 100;

    /// <summary>Smallest factor a window is shrunk to when it does not fit the screen (text stays readable).</summary>
    public const double MinFitScale = 0.5;
}
