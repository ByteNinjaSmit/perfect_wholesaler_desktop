using System.Windows;
using System.Windows.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using Xunit;

namespace POS.Client.Tests.Helpers;

public class UiScaleMathTests
{
    [Theory]
    [InlineData(0, 100)]
    [InlineData(-50, 100)]
    [InlineData(1, 60)]
    [InlineData(9999, 150)]
    [InlineData(84, 80)]
    [InlineData(85, 90)]
    [InlineData(int.MaxValue, 150)]
    public void Normalize_ClampsAndSnaps(int stored, int expected)
        => Assert.Equal(expected, UiScaleMath.Normalize(stored));

    [Theory]
    [InlineData(100, 110, 90)]
    [InlineData(150, 150, 140)]
    [InlineData(60, 70, 60)]
    [InlineData(0, 110, 90)]
    public void NextAndPrevious_StepWithinTheLimits(int percent, int next, int previous)
    {
        Assert.Equal(next, UiScaleMath.Next(percent));
        Assert.Equal(previous, UiScaleMath.Previous(percent));
    }

    [Fact]
    public void FitScale_KeepsTheUsersChoice_WhenItFits()
        => Assert.Equal(1.2, UiScaleMath.FitScale(1.2, new Size(400, 300), new Size(16, 40), new Size(1366, 728)), 6);

    [Fact]
    public void FitScale_ShrinksToTheTighterAxis_LeavingTheChromeAlone()
    {
        var scale = UiScaleMath.FitScale(1.0, new Size(1000, 860), new Size(16, 40), new Size(1366, 728));

        Assert.Equal((728 - 40) / 860.0, scale, 6);
    }

    [Fact]
    public void FitScale_NeverGoesBelowTheFloor()
        => Assert.Equal(UiScaleConstants.MinFitScale,
            UiScaleMath.FitScale(1.0, new Size(5000, 5000), new Size(0, 0), new Size(800, 600)));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(double.NaN, double.NaN)]
    [InlineData(double.PositiveInfinity, 0)]
    public void FitScale_UnusableSizes_DoNotLimit(double width, double height)
    {
        Assert.Equal(0.9, UiScaleMath.FitScale(0.9, new Size(width, height), new Size(0, 0), new Size(800, 600)), 6);
        Assert.Equal(0.9, UiScaleMath.FitScale(0.9, new Size(100, 100), new Size(0, 0), new Size(width, height)), 6);
    }

    [Theory]
    [InlineData(Key.OemPlus, ModifierKeys.Control, "in")]
    [InlineData(Key.OemPlus, ModifierKeys.Control | ModifierKeys.Shift, "in")]
    [InlineData(Key.Add, ModifierKeys.Control, "in")]
    [InlineData(Key.OemMinus, ModifierKeys.Control, "out")]
    [InlineData(Key.Subtract, ModifierKeys.Control, "out")]
    [InlineData(Key.D0, ModifierKeys.Control, "reset")]
    [InlineData(Key.NumPad0, ModifierKeys.Control, "reset")]
    [InlineData(Key.Add, ModifierKeys.None, null)]
    [InlineData(Key.Subtract, ModifierKeys.None, null)]
    [InlineData(Key.OemPlus, ModifierKeys.Shift, null)]
    [InlineData(Key.OemPlus, ModifierKeys.Control | ModifierKeys.Alt, null)]
    [InlineData(Key.S, ModifierKeys.Control, null)]
    public void Keys_ZoomOnlyWithControl(Key key, ModifierKeys modifiers, string? expected)
    {
        using var folder = new TempFolder();
        var service = new POS.Client.Services.UiScaleService(folder.Path);

        var command = WindowScaler.CommandFor(service, key, modifiers);

        Assert.Same(expected switch
        {
            "in" => service.ZoomInCommand,
            "out" => service.ZoomOutCommand,
            "reset" => service.ResetCommand,
            _ => null,
        }, command);
    }
}

/// <summary>A throw-away folder, so no test writes to the real %AppData%.</summary>
internal sealed class TempFolder : IDisposable
{
    public string Path { get; } =
        System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pw-uiscale-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (System.IO.Directory.Exists(Path)) System.IO.Directory.Delete(Path, recursive: true);
    }
}
