using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Services.LocalStore;

namespace POS.Client.Services;

/// <summary>
/// The per-PC screen size setting (<c>%AppData%\PerfectWholesaler\ui-scale.json</c>). A singleton reached through
/// <see cref="Instance"/> because it applies to every window, including Login, before any view model exists.
/// </summary>
public sealed class UiScaleService : ObservableObject
{
    private static readonly Lazy<UiScaleService> Shared = new(() => new UiScaleService());

    private readonly LocalJsonFileStore _file;
    private int _percent;

    /// <param name="directory">Folder override (tests); defaults to <see cref="LocalStorePaths.AppDataFolder"/>.</param>
    public UiScaleService(string? directory = null)
    {
        _file = new LocalJsonFileStore(LocalStorePaths.UiScaleFile, directory);
        _percent = UiScaleMath.Normalize(_file.Read<Settings>().Percent);

        ZoomInCommand = new RelayCommand(() => SetPercent(UiScaleMath.Next(Percent)),
            () => Percent < UiScaleConstants.MaxPercent);
        ZoomOutCommand = new RelayCommand(() => SetPercent(UiScaleMath.Previous(Percent)),
            () => Percent > UiScaleConstants.MinPercent);
        ResetCommand = new RelayCommand(() => SetPercent(UiScaleConstants.DefaultPercent),
            () => Percent != UiScaleConstants.DefaultPercent);
    }

    public static UiScaleService Instance => Shared.Value;

    public int Percent => _percent;
    public double Scale => Percent / 100.0;
    public string PercentText => $"{Percent}%";

    public IRelayCommand ZoomInCommand { get; }
    public IRelayCommand ZoomOutCommand { get; }
    public IRelayCommand ResetCommand { get; }

    public event EventHandler? Changed;

    private void SetPercent(int percent)
    {
        if (!SetProperty(ref _percent, UiScaleMath.Normalize(percent), nameof(Percent))) return;
        _file.Write(new Settings { Percent = Percent });
        OnPropertyChanged(nameof(Scale));
        OnPropertyChanged(nameof(PercentText));
        ZoomInCommand.NotifyCanExecuteChanged();
        ZoomOutCommand.NotifyCanExecuteChanged();
        ResetCommand.NotifyCanExecuteChanged();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private sealed class Settings
    {
        public int Percent { get; set; }
    }
}
