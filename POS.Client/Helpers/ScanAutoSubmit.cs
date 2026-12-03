using System.Diagnostics;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace POS.Client.Helpers;

/// <summary>
/// Makes a scan box add the item the moment a barcode reader finishes — no Enter key needed and
/// no search dropdown in between. A reader types a whole code in a few milliseconds; when the
/// box's text changes in such a burst it is treated as a scan:
/// <list type="bullet">
/// <item><paramref name="onScanStart"/> runs once (the view model stops its live search / dropdown).</item>
/// <item>When the burst goes quiet (or the reader sends its own Enter), <paramref name="onScanComplete"/>
/// runs exactly once with the scanned code.</item>
/// </list>
/// Human typing (slower than <see cref="ScanBurstDetector.MaxInterKeyMs"/>) keeps the normal
/// type-ahead dropdown and Enter behaviour.
/// </summary>
public sealed class ScanAutoSubmit
{
    /// <summary>Quiet time after the last scanned char before the code is submitted.</summary>
    private const int SubmitAfterIdleMs = 90;

    private static readonly Stopwatch Clock = Stopwatch.StartNew();

    private readonly TextBox _box;
    private readonly Action _onScanStart;
    private readonly Func<string, Task> _onScanComplete;
    private readonly ScanBurstDetector _detector = new();
    private readonly DispatcherTimer _idle;
    private bool _scanning;

    private ScanAutoSubmit(TextBox box, Action onScanStart, Func<string, Task> onScanComplete)
    {
        _box = box;
        _onScanStart = onScanStart;
        _onScanComplete = onScanComplete;
        _idle = new DispatcherTimer(DispatcherPriority.Input, box.Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(SubmitAfterIdleMs),
        };
        _idle.Tick += (_, _) => _ = SubmitAsync();
        box.TextChanged += OnTextChanged;
        // Runs before the box's own KeyDown handler: a reader's Enter submits the scan, not the dropdown.
        box.PreviewKeyDown += OnPreviewKeyDown;
    }

    public static ScanAutoSubmit Attach(TextBox box, Action onScanStart, Func<string, Task> onScanComplete)
        => new(box, onScanStart, onScanComplete);

    /// <summary>True while a reader burst is being received (callers skip live search).</summary>
    public bool IsScanning => _scanning;

    private void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(_box.Text))
        {
            // Programmatic clear after an add — not part of any burst.
            _detector.Reset();
            return;
        }

        var phase = _detector.Register(Clock.ElapsedMilliseconds);
        if (phase == ScanKeyPhase.ScanConfirmed && !_scanning)
        {
            _scanning = true;
            _onScanStart();
        }
        if (_scanning)
        {
            _idle.Stop();
            _idle.Start();
        }
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!_scanning || (e.Key != Key.Enter && e.Key != Key.Return)) return;
        e.Handled = true;
        _ = SubmitAsync();
    }

    private async Task SubmitAsync()
    {
        _idle.Stop();
        if (!_scanning) return;
        _scanning = false;
        _detector.Reset();
        var code = _box.Text?.Trim() ?? string.Empty;
        if (code.Length == 0) return;
        await _onScanComplete(code);
    }
}
