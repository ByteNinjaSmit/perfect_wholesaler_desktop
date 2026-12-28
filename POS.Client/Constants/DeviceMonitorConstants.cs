namespace POS.Client.Constants;

/// <summary>Fixed values of the computer Monitor. Wire values and limits match the server (/devices).</summary>
public static class DeviceMonitorConstants
{
    public const string NavKey = "Monitor";

    public const string Route = "devices";
    public const string HeartbeatRoute = "devices/heartbeat";

    public const string DeviceIdSalt = "pw-pos";

    public const int MaxPrinters = 30;
    public const int MaxPeripherals = 40;
    public const int MaxTextLength = 120;
    public const int MaxLabelLength = 60;

    /// <summary>Above this round trip the connection is shown as slow (same limit as the server's problem note).</summary>
    public const long SlowLatencyMs = 900;

    public static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan MaxInterval = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromSeconds(60);
    /// <summary>How often printers and devices are looked at again between two heartbeats.</summary>
    public static readonly TimeSpan ChangeCheckInterval = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan ProbeTimeLimit = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(10);
    /// <summary>Longest the signed_out / closing signal may take, waiting for a heartbeat in flight included.</summary>
    public static readonly TimeSpan FinalSignalTimeout = TimeSpan.FromSeconds(2);
    /// <summary>Part of that time a heartbeat in flight is given to finish before it is abandoned.</summary>
    public static readonly TimeSpan InFlightGrace = TimeSpan.FromMilliseconds(1200);
    public static readonly TimeSpan ScreenRefreshInterval = TimeSpan.FromSeconds(15);

    public static class Events
    {
        public const string Alive = "alive";
        public const string SignedOut = "signed_out";
        public const string Closing = "closing";
    }

    public static class Statuses
    {
        public const string Active = "active";
        public const string SignedOut = "signed_out";
        public const string Closed = "closed";
        public const string Offline = "offline";
    }

    public static class Connections
    {
        public const string Usb = "usb";
        public const string Network = "network";
        public const string Virtual = "virtual";
        public const string Other = "other";
    }

    public static class PrinterStates
    {
        public const string Ready = "ready";
        public const string Printing = "printing";
        public const string Pdf = "pdf";
        public const string Offline = "offline";
        public const string Disconnected = "disconnected";
        public const string PaperOut = "paper_out";
        public const string Attention = "attention";
        public const string NotFound = "not_found";

        public const string NotFoundText = "Printer not found";
        public const string UnknownText = "Unknown";

        /// <summary>A bill sent to a printer in one of these states does not come out.</summary>
        public static readonly IReadOnlySet<string> Problems =
            new HashSet<string> { Offline, Disconnected, PaperOut, Attention, NotFound };
    }

    public static class Uses
    {
        public const string Bills = "Bills";
        public const string A4 = "A4";
    }

    public static class Kinds
    {
        public const string Scanner = "scanner";
        public const string Keyboard = "keyboard";
        public const string Mouse = "mouse";
        public const string Camera = "camera";
        public const string Storage = "storage";
        public const string Serial = "serial";
        public const string Audio = "audio";
        public const string Network = "network";
        public const string Display = "display";
        public const string Other = "other";

        /// <summary>Most relevant to a billing counter first (order of the list, and what survives the limit).</summary>
        public static readonly IReadOnlyList<string> ByImportance = new[]
        {
            Scanner, Serial, Keyboard, Mouse, Camera, Storage, Network, Display, Audio, Other,
        };
    }
}
