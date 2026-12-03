using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.ViewModels.Reports;
using Xunit;

namespace POS.Client.Tests.Reports;

public class ScopePickerOptionsBuilderTests
{
    private static readonly StoreOption[] Stores =
    {
        new("", ReportScopes.AllStoresLabel), // placeholder entry the VM keeps in Stores
        new("s1", "Andheri"),
        new("s2", "Borivali"),
    };

    [Fact]
    public void ScopeAware_ListsAggregates_Header_ThenEachStore()
    {
        var options = ScopePickerOptionsBuilder.Build(Stores, includeAggregateScopes: true);

        Assert.Equal(
            new[] { ReportScopes.CompanyLabel, ReportScopes.WarehouseLabel, ReportScopes.AllStoresLabel, ReportScopes.StoresHeaderLabel, "Andheri", "Borivali" },
            options.Select(o => o.Label));
        Assert.Equal(
            new[] { ScopePickerKind.Company, ScopePickerKind.Warehouse, ScopePickerKind.AllStores, ScopePickerKind.Header, ScopePickerKind.Store, ScopePickerKind.Store },
            options.Select(o => o.Kind));
    }

    [Fact]
    public void Header_IsNotSelectable_StoresCarryIdAndStoreScope()
    {
        var options = ScopePickerOptionsBuilder.Build(Stores, includeAggregateScopes: true);

        var header = Assert.Single(options, o => o.Kind == ScopePickerKind.Header);
        Assert.False(header.IsSelectable);

        var store = options.Single(o => o.StoreId == "s2");
        Assert.True(store.IsSelectable);
        Assert.Equal(ReportScopes.Store, store.ScopeValue);
        Assert.Equal("Borivali", store.Label);
    }

    [Fact]
    public void ListReport_HasAllStoresAndEachStore_NoCompanyWarehouseOrHeader()
    {
        var options = ScopePickerOptionsBuilder.Build(Stores, includeAggregateScopes: false);

        Assert.Equal(new[] { ReportScopes.AllStoresLabel, "Andheri", "Borivali" }, options.Select(o => o.Label));
        Assert.DoesNotContain(options, o => o.Kind is ScopePickerKind.Company or ScopePickerKind.Warehouse or ScopePickerKind.Header);
    }

    [Fact]
    public void NeverOffersFranchiseScope()
    {
        var options = ScopePickerOptionsBuilder.Build(Stores, includeAggregateScopes: true);
        Assert.DoesNotContain(options, o => o.ScopeValue == ReportScopes.Franchise);
    }

    [Fact]
    public void NoStores_OmitsHeader()
    {
        var options = ScopePickerOptionsBuilder.Build(null, includeAggregateScopes: true);

        Assert.Equal(3, options.Count);
        Assert.DoesNotContain(options, o => o.Kind == ScopePickerKind.Header);
    }

    [Fact]
    public void DuplicateStoreIds_AreListedOnce()
    {
        var options = ScopePickerOptionsBuilder.Build(
            new[] { new StoreOption("s1", "Andheri"), new StoreOption("s1", "Andheri") }, includeAggregateScopes: false);

        Assert.Single(options, o => o.StoreId == "s1");
    }

    [Theory]
    [InlineData("franchise", ReportScopes.AllStores)]
    [InlineData("FRANCHISE", ReportScopes.AllStores)]
    [InlineData(null, ReportScopes.Company)]
    [InlineData("", ReportScopes.Company)]
    [InlineData("warehouse", ReportScopes.Warehouse)]
    [InlineData("store", ReportScopes.Store)]
    [InlineData("all_stores", ReportScopes.AllStores)]
    public void Normalize_MapsFranchiseAndEmpty(string? input, string expected)
        => Assert.Equal(expected, ReportScopes.Normalize(input));
}
