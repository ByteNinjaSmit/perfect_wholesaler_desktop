using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using POS.Client.Services;
using POS.Client.Views;
using POS.Client.Views.Common;
using POS.Client.Views.Labels;
using POS.Client.Views.Products;

namespace POS.Client.Helpers;

/// <summary>
/// Draws every window at the screen size the user chose (<see cref="UiScaleService"/>) and shrinks a dialog that is
/// taller or wider than the screen, so its Save / Close buttons stay reachable. The window content gets a
/// <see cref="FrameworkElement.LayoutTransform"/>; dialogs are resized with it, the main window only reflows and is
/// zoomed out on a narrow screen (<see cref="UiScaleMath.MainWindowScale"/>).
/// </summary>
public static class WindowScaler
{
    private const double Tolerance = 0.001;
    private const string PrintWindowSuffix = "PrintWindow";

    // Besides the *PrintWindow classes: the other print surfaces, and the label designer with its own zoom.
    private static readonly HashSet<Type> OtherExcludedWindows = new()
    {
        typeof(PrintPreviewWindow), typeof(LabelDesignerWindow), typeof(BulkBarcodeWindow),
    };

    private static readonly ConditionalWeakTable<Window, ScaleState> States = new();
    private static readonly ConditionalWeakTable<Window, DeclaredSize> Declared = new();
    private static readonly HashSet<Type> TrackedTypes = new();
    private static bool _attached;

    /// <summary>Hooks every window the app opens from now on. Safe to call more than once.</summary>
    public static void Attach()
    {
        if (_attached) return;
        _attached = true;

        foreach (var type in typeof(WindowScaler).Assembly.GetTypes())
        {
            if (type.IsSubclassOf(typeof(Window)) && !IsExcluded(type)) TrackDeclaredSize(type);
        }

        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
            new RoutedEventHandler((sender, _) => Apply((Window)sender)));
        EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewKeyDownEvent,
            new KeyEventHandler(OnPreviewKeyDown));
        UiScaleService.Instance.Changed += (_, _) =>
        {
            if (Application.Current is not { } app) return;
            foreach (Window window in app.Windows) Apply(window);
        };
    }

    /// <summary>
    /// Notes the Width and Height each window of this type is given in XAML. Needed because Windows cuts a window
    /// taller than the screen and WPF writes the cut size back into <see cref="FrameworkElement.Height"/> before
    /// any event a scaler can hook. Call before the first window of the type is created.
    /// </summary>
    public static void TrackDeclaredSize(Type windowType)
    {
        if (!TrackedTypes.Add(windowType)) return;
        try
        {
            FrameworkElement.WidthProperty.OverrideMetadata(windowType, new FrameworkPropertyMetadata(
                (window, e) => NoteFirstSize(window, e, (size, value) => size.Width = value)));
            FrameworkElement.HeightProperty.OverrideMetadata(windowType, new FrameworkPropertyMetadata(
                (window, e) => NoteFirstSize(window, e, (size, value) => size.Height = value)));
        }
        catch (Exception ex) { Trace.TraceWarning($"Declared size of {windowType.Name} not tracked: {ex.Message}"); }
    }

    /// <summary>
    /// The one rule for windows that are never transformed or resized: bill and label printing measures their
    /// visuals, which must come out byte for byte the same at any screen size.
    /// </summary>
    public static bool IsExcluded(Type windowType) =>
        windowType.Name.EndsWith(PrintWindowSuffix, StringComparison.Ordinal) || OtherExcludedWindows.Contains(windowType);

    /// <summary>
    /// The zoom command of a key press: Ctrl with + / - / 0, Shift allowed (Ctrl+Shift+= is "+"), Alt not (AltGr).
    /// Null for every other key, so plain + and - still reach the billing screens.
    /// </summary>
    public static ICommand? CommandFor(UiScaleService scale, Key key, ModifierKeys modifiers)
    {
        if (!modifiers.HasFlag(ModifierKeys.Control) || modifiers.HasFlag(ModifierKeys.Alt)) return null;
        return key switch
        {
            Key.OemPlus or Key.Add => scale.ZoomInCommand,
            Key.OemMinus or Key.Subtract => scale.ZoomOutCommand,
            Key.D0 or Key.NumPad0 => scale.ResetCommand,
            _ => null,
        };
    }

    /// <summary>Applies the current setting to a laid-out window. Never throws.</summary>
    public static void Apply(Window window)
    {
        try { Apply(window, UiScaleService.Instance.Scale, SystemParameters.WorkArea); }
        catch (Exception ex) { LogFailure(window, ex); }
    }

    /// <summary>Applies <paramref name="userScale"/> to a laid-out window on a screen of <paramref name="workArea"/>.</summary>
    public static void Apply(Window window, double userScale, Rect workArea)
    {
        try
        {
            if (IsExcluded(window.GetType()) || window.Content is not FrameworkElement root) return;

            var state = States.GetValue(window, Track);
            if (root.LayoutTransform is { } current && !current.Value.IsIdentity
                && !ReferenceEquals(current, state.Transform)) return;

            if (window is MainWindow)
            {
                ApplyToMainWindow(window, root, state, userScale, workArea);
            }
            else if (window.WindowState != WindowState.Normal)
            {
                // No resizing now; a minimised or maximised dialog is fitted again when it is restored.
                state.RefitOnRestore = true;
                SetScale(root, state, userScale);
            }
            else
            {
                FitDialog(window, root, state, userScale, workArea);
            }
        }
        catch (Exception ex) { LogFailure(window, ex); }
    }

    private static void ApplyToMainWindow(Window window, FrameworkElement root, ScaleState state, double userScale,
        Rect workArea)
    {
        if (!state.FollowsSize)
        {
            state.FollowsSize = true;
            window.SizeChanged += (_, _) => Rezoom(window);
        }
        state.UserScale = userScale;
        if (window.WindowState == WindowState.Normal && !state.MainWindowFitted)
        {
            FitMainWindow(window, workArea);
            state.MainWindowFitted = true;
            window.UpdateLayout();
        }
        ZoomMainWindow(window, root, state);
    }

    private static void Rezoom(Window window)
    {
        try
        {
            if (window.Content is FrameworkElement root && States.TryGetValue(window, out var state))
                ZoomMainWindow(window, root, state);
        }
        catch (Exception ex) { LogFailure(window, ex); }
    }

    // The client area, not the window: borders and the title bar take no layout room.
    private static void ZoomMainWindow(Window window, FrameworkElement root, ScaleState state)
    {
        if (window.WindowState == WindowState.Minimized || VisualTreeHelper.GetChildrenCount(window) == 0
            || VisualTreeHelper.GetChild(window, 0) is not FrameworkElement client || client.ActualWidth <= 0) return;
        SetScale(root, state, UiScaleMath.MainWindowScale(state.UserScale, client.ActualWidth));
    }

    // A scaling failure must never block billing: the window just stays as it was.
    private static void LogFailure(Window window, Exception ex) =>
        Trace.TraceWarning($"Screen scaling skipped for {window.GetType().Name}: {ex.Message}");

    private static void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (CommandFor(UiScaleService.Instance, e.Key, e.KeyboardDevice.Modifiers) is not { } command) return;
        if (command.CanExecute(null)) command.Execute(null);
        e.Handled = true;
    }

    // The first value after "not set" is the designed one; later changes are the screen, the user or this class.
    private static void NoteFirstSize(DependencyObject target, DependencyPropertyChangedEventArgs e,
        Action<DeclaredSize, double> store)
    {
        if (target is Window window && e.OldValue is double.NaN && e.NewValue is double value)
            store(Declared.GetOrCreateValue(window), value);
    }

    private static ScaleState Track(Window window)
    {
        window.StateChanged += (_, _) =>
        {
            if (window.WindowState != WindowState.Normal || !States.TryGetValue(window, out var state)
                || !state.RefitOnRestore) return;
            state.RefitOnRestore = false;
            Apply(window);
        };
        return new ScaleState();
    }

    private static void SetScale(FrameworkElement root, ScaleState state, double scale)
    {
        // Untouched window at 100%: leave it without any transform.
        if (state.Transform == null && Math.Abs(scale - 1) < Tolerance) return;
        if (state.Transform != null && Math.Abs(state.Transform.ScaleX - scale) < Tolerance) return;
        state.Transform = new ScaleTransform(scale, scale);
        root.LayoutTransform = state.Transform;
    }

    private static void FitMainWindow(Window window, Rect workArea)
    {
        var width = Math.Min(window.Width, workArea.Width);
        var height = Math.Min(window.Height, workArea.Height);
        if (!(width < window.Width) && !(height < window.Height)) return;

        var centre = CentreOf(window);
        window.MinWidth = Math.Min(window.MinWidth, workArea.Width);
        window.MinHeight = Math.Min(window.MinHeight, workArea.Height);
        if (width < window.Width) window.Width = width;
        if (height < window.Height) window.Height = height;
        MoveTo(window, centre, new Size(width, height), workArea);
    }

    private static void FitDialog(Window window, FrameworkElement root, ScaleState state, double userScale, Rect workArea)
    {
        if ((state.Design ??= DialogDesign.Capture(window, root)) is not { } design) return;

        var autoWidth = window.SizeToContent is SizeToContent.Width or SizeToContent.WidthAndHeight;
        var autoHeight = window.SizeToContent is SizeToContent.Height or SizeToContent.WidthAndHeight;
        var content = autoHeight ? new Size(design.Content.Width, NaturalHeight(root, state, design)) : design.Content;

        var scale = UiScaleMath.FitScale(userScale, content, design.Chrome, workArea.Size);
        if (state.Transform == null && Math.Abs(scale - 1) < Tolerance) return;

        var target = new Size(
            Math.Min(content.Width * scale + design.Chrome.Width, workArea.Width),
            Math.Min(content.Height * scale + design.Chrome.Height, workArea.Height));
        var centre = CentreOf(window);
        SetScale(root, state, scale);

        double Scaled(double size, double chrome) => Math.Max(0, size - chrome) * scale + chrome;
        double Min(double original, double chrome, double size) =>
            original > 0 ? Math.Min(Scaled(original, chrome), size) : original;
        double Max(double original, double chrome, double size, bool auto, double available)
        {
            if (auto) return Math.Min(double.IsFinite(original) ? Scaled(original, chrome) : available, available);
            return double.IsFinite(original) ? Math.Min(Math.Max(Scaled(original, chrome), size), available) : original;
        }

        window.MinWidth = Min(design.MinSize.Width, design.Chrome.Width, target.Width);
        window.MinHeight = Min(design.MinSize.Height, design.Chrome.Height, target.Height);
        window.MaxWidth = Max(design.MaxWidth, design.Chrome.Width, target.Width, autoWidth, workArea.Width);
        window.MaxHeight = Max(design.MaxHeight, design.Chrome.Height, target.Height, autoHeight, workArea.Height);
        if (!autoWidth) window.Width = target.Width;
        if (!autoHeight) window.Height = target.Height;
        MoveTo(window, centre, target, workArea);
    }

    // Height the content wants at its design width, measured live: rows added after the first load count.
    private static double NaturalHeight(FrameworkElement root, ScaleState state, DialogDesign design)
    {
        var scale = state.Transform?.ScaleX ?? 1;
        var margin = root.Margin;
        root.Measure(new Size(design.Content.Width * scale + margin.Left + margin.Right, double.PositiveInfinity));
        var height = Math.Max(0, root.DesiredSize.Height - margin.Top - margin.Bottom) / scale;
        root.InvalidateMeasure();
        return double.IsFinite(design.MaxHeight)
            ? Math.Min(height, Math.Max(0, design.MaxHeight - design.Chrome.Height))
            : height;
    }

    private static Point CentreOf(Window window) =>
        new(window.Left + window.ActualWidth / 2, window.Top + window.ActualHeight / 2);

    // Keeps the centre; pulls the window inside the work area only when it is on that screen.
    private static void MoveTo(Window window, Point centre, Size size, Rect workArea)
    {
        if (double.IsNaN(centre.X) || double.IsNaN(centre.Y)) return;
        var left = centre.X - size.Width / 2;
        var top = centre.Y - size.Height / 2;
        if (workArea.Contains(centre))
        {
            left = Math.Max(workArea.Left, Math.Min(left, workArea.Right - size.Width));
            top = Math.Max(workArea.Top, Math.Min(top, workArea.Bottom - size.Height));
        }
        window.Left = left;
        window.Top = top;
    }

    private sealed class DeclaredSize
    {
        public double Width { get; set; } = double.NaN;
        public double Height { get; set; } = double.NaN;
    }

    private sealed class ScaleState
    {
        /// <summary>The transform set here; null while the window is untouched.</summary>
        public ScaleTransform? Transform { get; set; }
        public DialogDesign? Design { get; set; }
        public bool MainWindowFitted { get; set; }
        /// <summary>Main window only: its zoom follows its width, with the user's last choice.</summary>
        public bool FollowsSize { get; set; }
        public double UserScale { get; set; } = 1;
        public bool RefitOnRestore { get; set; }
    }

    /// <summary>A dialog as its XAML designed it, read at first load before any transform.</summary>
    /// <param name="Content">Content size in its own units (without the chrome).</param>
    /// <param name="Chrome">Title bar, borders and the content's margin: none of these scale.</param>
    private sealed record DialogDesign(Size Content, Size Chrome, Size MinSize, double MaxWidth, double MaxHeight)
    {
        public static DialogDesign? Capture(Window window, FrameworkElement root)
        {
            if (VisualTreeHelper.GetChildrenCount(window) == 0
                || VisualTreeHelper.GetChild(window, 0) is not FrameworkElement client
                || client.ActualWidth <= 0 || client.ActualHeight <= 0) return null;

            var margin = root.Margin;
            var chrome = new Size(
                Math.Max(0, window.ActualWidth - client.ActualWidth + margin.Left + margin.Right),
                Math.Max(0, window.ActualHeight - client.ActualHeight + margin.Top + margin.Bottom));
            // The declared size, when there is one: the actual size may already be cut by the screen or MaxHeight.
            Declared.TryGetValue(window, out var declared);
            var width = FirstSet(declared?.Width, window.Width, window.ActualWidth);
            var height = FirstSet(declared?.Height, window.Height, window.ActualHeight);
            return new DialogDesign(
                new Size(Math.Max(0, width - chrome.Width), Math.Max(0, height - chrome.Height)),
                chrome, new Size(window.MinWidth, window.MinHeight), window.MaxWidth, window.MaxHeight);
        }

        private static double FirstSet(double? declared, double current, double actual) =>
            declared is { } size && !double.IsNaN(size) ? size : double.IsNaN(current) ? actual : current;
    }
}
