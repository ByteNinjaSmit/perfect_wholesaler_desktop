namespace POS.Client.Helpers;

/// <summary>Where a character sits in a possible barcode-reader burst.</summary>
public enum ScanKeyPhase
{
    /// <summary>First char of a (possible) burst - nothing proven yet.</summary>
    BurstStart,
    /// <summary>Fast follow-up char, but still fewer than <see cref="ScanBurstDetector.MinBurstChars"/>.</summary>
    Building,
    /// <summary>This char proves the burst is a scanner (threshold just reached).</summary>
    ScanConfirmed,
    /// <summary>Burst already confirmed; this char belongs to it.</summary>
    ScanContinuing,
}

/// <summary>
/// Pure inter-key timing classifier that tells a USB barcode reader (chars a few ms apart)
/// from a human typist. No WPF, no clock of its own - callers pass a millisecond timestamp,
/// which keeps it trivially unit-testable.
/// </summary>
public sealed class ScanBurstDetector
{
    /// <summary>Max gap between chars for them to count as a (not yet confirmed) burst.</summary>
    public const int MaxInterKeyMs = 35;
    /// <summary>A confirmed burst ends once this much time passes without a char.</summary>
    public const int BurstTimeoutMs = 150;
    /// <summary>Fast chars needed before the burst is treated as a scan.</summary>
    public const int MinBurstChars = 3;

    private long _lastMs = long.MinValue;
    private int _count;

    public bool IsScan { get; private set; }
    public int Count => _count;

    /// <summary>Registers a char arriving at <paramref name="nowMs"/> and classifies it.</summary>
    public ScanKeyPhase Register(long nowMs)
    {
        if (_lastMs != long.MinValue && nowMs - _lastMs > (IsScan ? BurstTimeoutMs : MaxInterKeyMs))
            Reset();

        _lastMs = nowMs;
        _count++;

        if (IsScan) return ScanKeyPhase.ScanContinuing;
        if (_count == 1) return ScanKeyPhase.BurstStart;
        if (_count < MinBurstChars) return ScanKeyPhase.Building;

        IsScan = true;
        return ScanKeyPhase.ScanConfirmed;
    }

    /// <summary>True while a confirmed scan burst is still "hot" (last char within the timeout).</summary>
    public bool IsScanActive(long nowMs) => IsScan && nowMs - _lastMs <= BurstTimeoutMs;

    public void Reset()
    {
        _lastMs = long.MinValue;
        _count = 0;
        IsScan = false;
    }
}
