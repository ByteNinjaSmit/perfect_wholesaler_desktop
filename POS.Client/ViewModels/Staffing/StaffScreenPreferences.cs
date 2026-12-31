using POS.Client.Constants;
using POS.Client.Services.LocalStore;

namespace POS.Client.ViewModels.Staffing;

/// <summary>Choices of the Staff screen remembered on this PC.</summary>
public class StaffScreenPreferences
{
    private readonly LocalJsonFileStore _store;

    public StaffScreenPreferences(LocalJsonFileStore store) => _store = store;

    public StaffScreenPreferences() : this(new LocalJsonFileStore(StaffHub.ScreenPreferencesFile)) { }

    public bool PanelHidden
    {
        get => _store.Read<Data>().PanelHidden;
        set => _store.Update<Data>(d => d.PanelHidden = value);
    }

    public sealed class Data
    {
        public bool PanelHidden { get; set; }
    }
}
