using Microsoft.Extensions.DependencyInjection;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;
using POS.Client.ViewModels.Billing;

namespace POS.Client.Views.Sales;

/// <summary>
/// Builds the one billing screen for a given <see cref="SaleBillingProfile"/>: the same
/// <see cref="SalesView"/> / <see cref="SalesViewModel"/>, wired to retail or warehouse behaviour.
/// </summary>
public sealed class SalesViewFactory
{
    private readonly IServiceProvider _services;

    public SalesViewFactory(IServiceProvider services) => _services = services;

    public SalesView Create(SaleBillingProfile profile)
    {
        var viewModel = ActivatorUtilities.CreateInstance<SalesViewModel>(_services, profile);
        return new SalesView(viewModel, _services.GetRequiredService<IProductService>(), _services);
    }

    /// <summary>Head-office Warehouse Selling screen.</summary>
    public SalesView CreateWarehouse() => Create(SaleBillingProfiles.Warehouse(_services));
}
