using System.Windows;
using POS.Client.Constants;

namespace POS.Client.Helpers;

/// <summary>Pure arithmetic of the screen size setting.</summary>
public static class UiScaleMath
{
    /// <summary>A usable percent: on a step and within the limits. Zero or negative (nothing stored) is the default.</summary>
    public static int Normalize(int percent)
    {
        if (percent <= 0) return UiScaleConstants.DefaultPercent;
        var clamped = Math.Clamp(percent, UiScaleConstants.MinPercent, UiScaleConstants.MaxPercent);
        return (int)Math.Round(clamped / (double)UiScaleConstants.StepPercent, MidpointRounding.AwayFromZero)
               * UiScaleConstants.StepPercent;
    }

    public static int Next(int percent) => Normalize(Normalize(percent) + UiScaleConstants.StepPercent);

    public static int Previous(int percent) => Normalize(Normalize(percent) - UiScaleConstants.StepPercent);

    /// <summary>
    /// The factor a window is drawn at: the user's choice, reduced until content plus chrome (title bar, borders,
    /// margins) fits the work area, never below <see cref="UiScaleConstants.MinFitScale"/>. An axis with no usable
    /// size does not limit the factor.
    /// </summary>
    public static double FitScale(double userScale, Size designContent, Size chrome, Size workArea)
    {
        var scale = double.IsFinite(userScale) && userScale > 0 ? userScale : 1.0;
        scale = Limit(scale, designContent.Width, chrome.Width, workArea.Width);
        scale = Limit(scale, designContent.Height, chrome.Height, workArea.Height);
        return Math.Max(scale, UiScaleConstants.MinFitScale);
    }

    /// <summary>
    /// The factor the main window is drawn at: the user's choice, and on a window narrower than
    /// <see cref="UiScaleConstants.MainWindowDesignWidth"/> small enough to give the screens that width. A user who
    /// zoomed out further than that keeps their choice; one who zoomed in gets that much of the fitted size.
    /// </summary>
    public static double MainWindowScale(double userScale, double clientWidth)
    {
        var user = double.IsFinite(userScale) && userScale > 0 ? userScale : 1.0;
        var fit = clientWidth > 0 ? Math.Min(1.0, clientWidth / UiScaleConstants.MainWindowDesignWidth) : 1.0;
        var scale = user < 1 ? Math.Min(user, fit) : user * fit;
        return Math.Max(scale, UiScaleConstants.MinFitScale);
    }

    private static double Limit(double scale, double design, double chrome, double available)
    {
        var fit = (available - chrome) / design;
        return design > 0 && fit > 0 && double.IsFinite(fit) ? Math.Min(scale, fit) : scale;
    }
}
