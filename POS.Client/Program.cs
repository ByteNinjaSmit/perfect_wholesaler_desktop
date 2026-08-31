using System;
using Velopack;

namespace POS.Client;

/// <summary>
/// Explicit process entry point.
///
/// <see cref="VelopackApp"/> must run before <b>any</b> WPF bootstrapping: when the
/// process was started by the installer / updater it is handling a hook
/// (<c>--veloapp-install</c>, <c>--veloapp-updated</c>, …), does its work and exits
/// the process itself. On a normal launch it returns immediately and we hand off
/// to WPF.
///
/// <c>App.xaml</c> is compiled as a Page (see the .csproj) so the WPF SDK does not
/// generate its own <c>Main()</c> that would run before this one.
/// </summary>
public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        VelopackApp.Build().Run();

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
