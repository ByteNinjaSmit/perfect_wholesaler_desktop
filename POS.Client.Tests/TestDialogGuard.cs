using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using POS.Client.Services;

namespace POS.Client.Tests;

/// <summary>Process-wide test setup that must run before any test touches WPF or shows a message.</summary>
internal static class TestDialogGuard
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        // No test may open a real dialog on the developer's desktop.
        DialogService.Interceptor = (_, _) => false;

        // The app's relative resource URIs resolve against Application.ResourceAssembly, which is the test host
        // here. WPF caches it on first use, so it must be set before ANY test runs, not when the first view test
        // starts (test order differs between machines). The public setter rejects this, hence reflection.
        typeof(Application).GetField("_resourceAssembly", BindingFlags.NonPublic | BindingFlags.Static)!
            .SetValue(null, typeof(POS.Client.App).Assembly);
    }
}

/// <summary>Classes that replace the process-wide dialog hook run one after the other.</summary>
internal static class DialogHook
{
    public const string Collection = "Dialog hook";
}
