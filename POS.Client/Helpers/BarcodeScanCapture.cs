using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace POS.Client.Helpers;

/// <summary>
/// Global barcode-reader capture for a scan / search box, like professional POS software:
/// whatever has focus on the owning window, reader characters land in the target box and the
/// reader's Enter triggers the target's own Enter handling exactly once.
///
/// Two modes:
/// <list type="bullet">
/// <item><b>Always route</b> (default, billing/entry screens) - if focus is not in an editable
/// field (grid, button, nothing focused...) every printable char goes straight to the target.</item>
/// <item><b>Burst only</b> (<c>burstOnly: true</c>, list/search screens) - nothing is ever
/// redirected on a plain keypress; only a timing-detected scanner burst is.</item>
/// </list>
/// In both modes, when focus is in ANOTHER editable field, a burst of fast chars
/// (<see cref="ScanBurstDetector"/>) is recognised as a scan: that field is restored to its prior
/// text and the burst continues in the target. Human typing is never hijacked.
/// </summary>
public sealed class BarcodeScanCapture
{
    private static readonly Stopwatch Clock = Stopwatch.StartNew();

    private readonly FrameworkElement _root;
    private readonly TextBox _target;
    private readonly Func<bool>? _canCapture;
    private readonly bool _burstOnly;
    private readonly ScanBurstDetector _detector = new();
    private readonly StringBuilder _burst = new();

    private Window? _hooked;
    private bool _routing;
    private long _lastRoutedMs;
    private Action? _restoreOriginal;

    private BarcodeScanCapture(FrameworkElement root, TextBox target, Func<bool>? canCapture, bool burstOnly)
    {
        _root = root;
        _target = target;
        _canCapture = canCapture;
        _burstOnly = burstOnly;
    }

    /// <summary>
    /// Attaches capture. <paramref name="root"/> is the view/window that owns the box; events are
    /// hooked on its host window while it is loaded, so "nothing focused" is covered and other
    /// windows/dialogs are never affected.
    /// </summary>
    public static void Attach(FrameworkElement root, TextBox target, Func<bool>? canCapture = null, bool burstOnly = false)
    {
        var capture = new BarcodeScanCapture(root, target, canCapture, burstOnly);
        root.Loaded   += (_, _) => capture.Hook();
        root.Unloaded += (_, _) => capture.Unhook();
        if (root.IsLoaded) capture.Hook();
    }

    // ── Hook lifetime ────────────────────────────────────────────────────────
    private void Hook()
    {
        var window = Window.GetWindow(_root);
        if (window is null || ReferenceEquals(window, _hooked)) return;
        Unhook();
        _hooked = window;
        window.PreviewTextInput += OnPreviewTextInput;
        window.PreviewKeyDown   += OnPreviewKeyDown;
    }

    private void Unhook()
    {
        if (_hooked is null) return;
        _hooked.PreviewTextInput -= OnPreviewTextInput;
        _hooked.PreviewKeyDown   -= OnPreviewKeyDown;
        _hooked = null;
        ResetState();
    }

    private void ResetState()
    {
        _detector.Reset();
        _burst.Clear();
        _routing = false;
        _restoreOriginal = null;
    }

    // ── Text input ───────────────────────────────────────────────────────────
    private void OnPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (e.Handled || string.IsNullOrEmpty(e.Text) || e.Text.Any(char.IsControl)) return;
        if (!CanCaptureNow(out var focused)) return;

        // Typing inside the target itself is plain typing - never interfere.
        if (focused is not null && IsInsideTarget(focused))
        {
            ResetState();
            return;
        }

        long now = Clock.ElapsedMilliseconds;
        bool editable = focused is not null && IsEditableText(focused);

        // Rule (a): focus is not in an editable field -> every printable char is a scan char.
        // (An editable DataGrid is excluded: typing a digit there legitimately starts a cell edit.)
        if (!editable && !_burstOnly && !(focused is not null && InEditableGrid(focused)))
        {
            bool continuing = _routing && now - _lastRoutedMs <= ScanBurstDetector.BurstTimeoutMs;
            if (!continuing && string.IsNullOrWhiteSpace(e.Text)) return; // lone Space on a button etc.
            Deliver(e.Text, replace: !continuing);
            _routing = true;
            _lastRoutedMs = now;
            e.Handled = true;
            return;
        }

        // Rule (b): focus is in some other control - decide by timing.
        var phase = _detector.Register(now);
        if (phase == ScanKeyPhase.BurstStart)
        {
            _burst.Clear();
            _restoreOriginal = focused is null ? null : SnapshotRestore(focused);
        }
        _burst.Append(e.Text);

        switch (phase)
        {
            case ScanKeyPhase.ScanConfirmed:
                _restoreOriginal?.Invoke();           // undo the chars that already leaked into the other box
                Deliver(_burst.ToString(), replace: true);
                break;
            case ScanKeyPhase.ScanContinuing:
                Deliver(e.Text, replace: false);
                break;
            default:
                return;                               // not proven yet - let the key through
        }

        _routing = true;
        _lastRoutedMs = now;
        e.Handled = true;
    }

    // ── Enter forwarding ─────────────────────────────────────────────────────
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Handled || e.Key != Key.Enter || !_routing) return;

        long now = Clock.ElapsedMilliseconds;
        bool hot = now - _lastRoutedMs <= ScanBurstDetector.BurstTimeoutMs;
        _routing = false;
        _detector.Reset();
        if (!hot || !CanCaptureNow(out var focused)) return;

        // Focus already in the target -> its own KeyDown handler runs exactly once, natively.
        if (focused is not null && IsInsideTarget(focused)) return;

        e.Handled = true;
        _target.Focus();
        RaiseEnterOnTarget();
    }

    private void RaiseEnterOnTarget()
    {
        var source = PresentationSource.FromVisual(_target);
        if (source is null) return;
        KeyEventArgs Make(RoutedEvent evt) =>
            new(Keyboard.PrimaryDevice, source, Environment.TickCount, Key.Enter) { RoutedEvent = evt };

        var preview = Make(Keyboard.PreviewKeyDownEvent);
        _target.RaiseEvent(preview);
        if (!preview.Handled) _target.RaiseEvent(Make(Keyboard.KeyDownEvent));
    }

    // ── Helpers ──────────────────────────────────────────────────────────────
    private bool CanCaptureNow(out DependencyObject? focused)
    {
        focused = Keyboard.FocusedElement as DependencyObject;

        if (!_root.IsLoaded || !_root.IsVisible) return false;
        if (!_target.IsVisible || !_target.IsEnabled || _target.IsReadOnly) return false;
        if (_hooked is null || !_hooked.IsActive) return false;
        if ((Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) != 0) return false;
        if (_canCapture is not null && !_canCapture()) return false;

        if (focused is not null)
        {
            // A popup (its own PresentationSource) or an open combo dropdown owns the keyboard.
            if (!ReferenceEquals(PresentationSource.FromDependencyObject(focused), PresentationSource.FromVisual(_hooked)))
                return false;
            if (IsInOpenDropDown(focused)) return false;
        }
        return true;
    }

    private bool IsInsideTarget(DependencyObject focused) =>
        ReferenceEquals(focused, _target) || IsDescendant(focused, _target);

    private static bool IsDescendant(DependencyObject node, DependencyObject ancestor)
    {
        for (var p = node; p is not null; p = GetParent(p))
            if (ReferenceEquals(p, ancestor)) return true;
        return false;
    }

    private static DependencyObject? GetParent(DependencyObject node) =>
        node is Visual or System.Windows.Media.Media3D.Visual3D
            ? VisualTreeHelper.GetParent(node) ?? LogicalTreeHelper.GetParent(node)
            : LogicalTreeHelper.GetParent(node);

    private static T? FindAncestor<T>(DependencyObject node) where T : DependencyObject
    {
        for (var p = node; p is not null; p = GetParent(p))
            if (p is T match) return match;
        return null;
    }

    private static bool InEditableGrid(DependencyObject focused) =>
        FindAncestor<DataGrid>(focused) is { IsReadOnly: false };

    private static bool IsInOpenDropDown(DependencyObject focused)
    {
        for (var p = focused; p is not null; p = GetParent(p))
            if (p is ComboBox { IsDropDownOpen: true }) return true;
        return false;
    }

    /// <summary>True for a control that accepts typed text right now (TextBox, PasswordBox...).</summary>
    private static bool IsEditableText(DependencyObject focused) => focused switch
    {
        TextBox tb         => tb.IsEnabled && !tb.IsReadOnly,
        PasswordBox pb     => pb.IsEnabled,
        TextBoxBase tbb    => tbb.IsEnabled && !tbb.IsReadOnly,
        _                  => false,
    };

    /// <summary>Captures the field's text/selection so chars that leaked into it can be undone.</summary>
    private static Action? SnapshotRestore(DependencyObject focused)
    {
        var textRestore = SnapshotTextRestore(focused);
        var grid = FindAncestor<DataGrid>(focused);
        if (grid is null) return textRestore;
        return () =>
        {
            textRestore?.Invoke();
            grid.CancelEdit();                      // a leaked char may have opened a cell edit
        };
    }

    private static Action? SnapshotTextRestore(DependencyObject focused)
    {
        switch (focused)
        {
            case TextBox tb:
            {
                string text = tb.Text; int start = tb.SelectionStart, length = tb.SelectionLength;
                return () =>
                {
                    tb.Text = text;
                    tb.Select(Math.Min(start, text.Length), Math.Min(length, Math.Max(0, text.Length - start)));
                };
            }
            case PasswordBox pb:
            {
                string password = pb.Password;
                return () => pb.Password = password;
            }
            default:
                return null;
        }
    }

    /// <summary>Moves focus to the target and puts <paramref name="text"/> in it, caret at end.</summary>
    private void Deliver(string text, bool replace)
    {
        _target.Focus();
        _target.Text = replace ? text : _target.Text + text;
        _target.Select(_target.Text.Length, 0);
    }
}
