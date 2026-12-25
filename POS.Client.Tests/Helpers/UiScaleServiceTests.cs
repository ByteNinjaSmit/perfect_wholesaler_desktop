using System.IO;
using POS.Client.Constants;
using POS.Client.Services;
using Xunit;

namespace POS.Client.Tests.Helpers;

public sealed class UiScaleServiceTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private string FilePath => Path.Combine(_folder.Path, LocalStorePaths.UiScaleFile);

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void FirstRun_Is100Percent_AndWritesNothing()
    {
        var service = new UiScaleService(_folder.Path);

        Assert.Equal(100, service.Percent);
        Assert.Equal("100%", service.PercentText);
        Assert.False(service.ResetCommand.CanExecute(null));
        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public void Zoom_IsRemembered_AndRaisesChanged()
    {
        var service = new UiScaleService(_folder.Path);
        var changes = 0;
        service.Changed += (_, _) => changes++;

        service.ZoomOutCommand.Execute(null);
        service.ZoomOutCommand.Execute(null);

        Assert.Equal(2, changes);
        Assert.Equal(0.8, service.Scale, 6);
        Assert.Equal("80%", new UiScaleService(_folder.Path).PercentText);

        service.ResetCommand.Execute(null);
        Assert.Equal(100, new UiScaleService(_folder.Path).Percent);
    }

    [Fact]
    public void Commands_StopAtTheLimits()
    {
        var service = new UiScaleService(_folder.Path);

        while (service.ZoomInCommand.CanExecute(null)) service.ZoomInCommand.Execute(null);
        Assert.Equal(UiScaleConstants.MaxPercent, service.Percent);

        while (service.ZoomOutCommand.CanExecute(null)) service.ZoomOutCommand.Execute(null);
        Assert.Equal(UiScaleConstants.MinPercent, service.Percent);
        Assert.True(service.ZoomInCommand.CanExecute(null));
    }

    [Theory]
    [InlineData("{ not json", 100)]
    [InlineData("{\"Percent\":0}", 100)]
    [InlineData("{\"Percent\":9999}", 150)]
    [InlineData("{\"Percent\":\"big\"}", 100)]
    [InlineData("[]", 100)]
    public void CorruptOrOutOfRangeFile_IsSafe(string json, int expected)
    {
        Directory.CreateDirectory(_folder.Path);
        File.WriteAllText(FilePath, json);

        Assert.Equal(expected, new UiScaleService(_folder.Path).Percent);
    }
}
