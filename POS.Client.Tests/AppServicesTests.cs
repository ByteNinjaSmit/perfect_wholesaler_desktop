using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace POS.Client.Tests;

/// <summary>A forgotten registration only shows when its screen is opened: check every one of them at once.</summary>
public class AppServicesTests
{
    [Fact]
    public void Every_registered_screen_and_service_can_be_built()
    {
        var configure = typeof(App).GetMethod("ConfigureServices", BindingFlags.NonPublic | BindingFlags.Static)!;
        var settings = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ApiSettings:BaseUrl"] = "http://127.0.0.1:1/" }).Build();
        var services = new ServiceCollection();
        configure.Invoke(null, new object[] { services, settings });

        // Checks the constructors only; nothing is created.
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        Assert.NotNull(provider);
    }
}
