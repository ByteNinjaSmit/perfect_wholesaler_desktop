using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IConnectivityService
{
    /// <summary>Latest known connectivity snapshot.</summary>
    ConnectivityStatus Current { get; }

    /// <summary>Raised on the UI thread whenever the snapshot changes.</summary>
    event EventHandler<ConnectivityStatus>? StatusChanged;

    /// <summary>Begins periodic background polling (idempotent).</summary>
    void Start();

    /// <summary>Forces an immediate connectivity probe.</summary>
    Task CheckNowAsync();
}
