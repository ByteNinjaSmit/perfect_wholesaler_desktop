using System;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace POS.Client.Tests.Views;

/// <summary>
/// One shared STA thread that owns the process' single WPF <see cref="Application"/> (an AppDomain can
/// host only one, and its resources are thread-affine), so view tests can load the real App resources.
/// </summary>
internal static class WpfStaHost
{
    private static readonly object Gate = new();
    private static Dispatcher? _dispatcher;

    private static Dispatcher Start()
    {
        lock (Gate)
        {
            if (_dispatcher != null) return _dispatcher;
            using var ready = new ManualResetEventSlim();
            Dispatcher? created = null;
            var thread = new Thread(() =>
            {
                // The app's relative resource URIs ("/Resources/Colors.xaml", used inside Styles.xaml itself) resolve against
                // Application.ResourceAssembly, which is the test host here. Point it at POS.Client, as at runtime
                // (its public setter refuses once the framework has read it).
                typeof(Application).GetField("_resourceAssembly", BindingFlags.NonPublic | BindingFlags.Static)!
                    .SetValue(null, typeof(POS.Client.App).Assembly);
                _ = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                created = Dispatcher.CurrentDispatcher;
                // Views built with null services queue binding work that throws in the view-model getters once the
                // dispatcher pumps. That is noise from the stand-ins, not a defect: it must not kill the test host.
                created.UnhandledException += (_, e) => e.Handled = true;
                ready.Set();
                Dispatcher.Run();
            }) { IsBackground = true, Name = "WpfStaHost" };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            ready.Wait();
            return _dispatcher = created!;
        }
    }

    /// <summary>
    /// Pumps the STA dispatcher until it is idle: Loaded events, layout and data bindings of everything built so far
    /// run now, as they would in the app (and not in the middle of a later test's synchronous layout pass).
    /// </summary>
    public static void Drain() => Start().Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    /// <summary>Runs <paramref name="action"/> on the STA thread and rethrows its failure on the caller.</summary>
    public static void Run(Action action)
    {
        Exception? failure = null;
        Start().Invoke(() =>
        {
            try { action(); }
            catch (Exception ex) { failure = ex; }
        });
        if (failure != null) throw new InvalidOperationException("WPF STA action failed: " + failure.Message, failure);
    }
}
