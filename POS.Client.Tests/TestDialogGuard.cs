using System.Runtime.CompilerServices;
using POS.Client.Services;

namespace POS.Client.Tests;

/// <summary>No test may open a real dialog on the developer's desktop.</summary>
internal static class TestDialogGuard
{
    [ModuleInitializer]
    internal static void Suppress() => DialogService.Interceptor = (_, _) => false;
}
