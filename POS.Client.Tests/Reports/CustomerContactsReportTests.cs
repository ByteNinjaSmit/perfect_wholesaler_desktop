using System.Text;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Billing;
using POS.Client.Tests.Help;
using POS.Client.ViewModels.Export;
using POS.Client.ViewModels.Reports;
using Xunit;

namespace POS.Client.Tests.Reports;

internal sealed class FakeContactsService : ICustomerContactsReportService
{
    public List<string> Mobiles { get; } = new();
    public List<ReportQuery> Queries { get; } = new();

    public Task<CustomerContactsResult> GetContactsAsync(ReportQuery query)
    {
        Queries.Add(query.Clone());
        var size = Math.Max(1, query.PageSize);
        var rows = Mobiles.Skip((query.Page - 1) * size).Take(size)
            .Select(m => new CustomerContactRow { Mobile = m, BillCount = 1 }).ToList();
        return Task.FromResult(new CustomerContactsResult
        {
            Rows = rows,
            Total = Mobiles.Count,
            Page = query.Page,
            Limit = size,
            TotalPages = Math.Max(1, (int)Math.Ceiling(Mobiles.Count / (double)size)),
        });
    }
}

internal sealed class FakeClipboard : IClipboardService
{
    public string? Text { get; private set; }
    public bool Succeeds { get; set; } = true;
    public bool TrySetText(string text) { if (Succeeds) Text = text; return Succeeds; }
}

internal sealed class FakeFinancialYears : IFinancialYearService
{
    public Task<List<FinancialYear>> GetAllAsync() => Task.FromResult(new List<FinancialYear>());
}

internal sealed class FakeAuth : IAuthService
{
    public FakeAuth(UserInfo? user) => CurrentUser = user;
    public UserInfo? CurrentUser { get; }
    public bool IsAuthenticated => CurrentUser != null;
    public string? Token => null;
#pragma warning disable CS0067 // events unused by the tests
    public event EventHandler<UserInfo?>? AuthStateChanged;
    public event EventHandler? SessionExpired;
#pragma warning restore CS0067
    public Task<AuthResponse> LoginAsync(LoginRequest request) => throw new NotSupportedException();
    public Task<bool> RefreshTokenAsync(string? failedToken = null) => throw new NotSupportedException();
    public Task<bool> TryRestoreSessionAsync() => throw new NotSupportedException();
    public void Logout() { }
}

internal sealed class NoopExporter : ITabularExportService
{
    public List<ExportFileType> Calls { get; } = new();
    public Task<ExportOutcome> ExportAsync(IExportableList source, ExportFileType type,
        IProgress<ExportProgress>? progress = null, CancellationToken ct = default)
    {
        Calls.Add(type);
        return Task.FromResult(new ExportOutcome(ExportStatus.Cancelled));
    }
}

public class CustomerContactsReportTests
{
    private static (CustomerContactsReportViewModel Vm, FakeContactsService Svc, FakeClipboard Clip, NoopExporter Exp) Build(
        bool superAdmin = true, string? storeId = null, params string[] grantedModules)
    {
        var svc = new FakeContactsService();
        var clip = new FakeClipboard();
        var exp = new NoopExporter();
        var user = new UserInfo { Username = "u", StoreId = storeId, StoreName = storeId == null ? null : "Andheri" };
        var vm = new CustomerContactsReportViewModel(svc, clip, new FakeFinancialYears(), new FakeStoreService(),
            new FakeAuth(user), new FakePermissions(superAdmin, grantedModules), exp);
        return (vm, svc, clip, exp);
    }

    [Fact]
    public void BuildUrl_SendsDateScopeStoreSearchAndPaging()
    {
        var url = CustomerContactsReportService.BuildUrl(new ReportQuery
        {
            From = new DateTime(2026, 4, 1), To = new DateTime(2026, 12, 3),
            Scope = "store", StoreId = "abc123", Search = " 98765 ", Page = 2, PageSize = 100,
        });

        Assert.Equal(
            "reports/customer-contacts?dateFrom=2026-04-01&dateTo=2026-12-03&scope=store&storeId=abc123&search=98765&page=2&limit=100",
            url);
    }

    [Fact]
    public void BuildUrl_OmitsUnsetFilters()
    {
        var url = CustomerContactsReportService.BuildUrl(new ReportQuery { Page = 1, PageSize = 50 });
        Assert.Equal("reports/customer-contacts?page=1&limit=50", url);
    }

    [Fact]
    public void JoinMobiles_OnePerLine_SkipsBlanks()
    {
        var text = CustomerContactsConstants.JoinMobiles(new[] { "9876543210", " ", "7012345678 " });
        Assert.Equal($"9876543210{Environment.NewLine}7012345678", text);
    }

    [Fact]
    public void CsvTableWriter_WritesHeaderThenOneMobilePerRow()
    {
        var columns = ExportColumnBuilder.For<CustomerContactRow>().Text("Mobile", r => r.Mobile).Build();
        var rows = new object[] { new CustomerContactRow { Mobile = "9876543210" }, new CustomerContactRow { Mobile = "7012345678" } };
        var doc = new ExportDocument("Customer Contacts", "Customer-Contacts", Array.Empty<(string, string)>(),
            new[] { new ExportSheet("Customer Contacts", columns, rows) });

        var bytes = CsvTableWriter.Build(doc);
        var text = Encoding.UTF8.GetString(bytes).TrimStart('﻿');

        Assert.Equal("Mobile\r\n9876543210\r\n7012345678\r\n", text);
    }

    [Fact]
    public async Task Load_NumbersRowsAcrossPages_AndUsesScope()
    {
        var (vm, svc, _, _) = Build();
        svc.Mobiles.AddRange(Enumerable.Range(0, 30).Select(i => $"98765432{i:00}"));
        vm.PageSize = 25;
        await vm.InitAsync();
        await vm.NextPageAsync();

        Assert.Equal(2, vm.Page);
        Assert.Equal(5, vm.Rows.Count);
        Assert.Equal(26, vm.Rows[0].RowNumber);
        Assert.Equal(30, vm.TotalCount);
        Assert.Equal(ReportScopes.Company, svc.Queries.Last().Scope);
        Assert.True(vm.SupportsCsvExport);
        Assert.False(vm.CanChooseFields);
    }

    [Fact]
    public async Task StoreScopedUser_QueryIsPinnedToOwnStore()
    {
        var (vm, svc, _, _) = Build(superAdmin: false, storeId: "store-1", AppModules.Sales);
        await vm.InitAsync();

        Assert.False(vm.ShowScopePicker);
        Assert.Equal("store-1", svc.Queries.Last().StoreId);
    }

    [Fact]
    public async Task CopyAll_CopiesEveryPage_OnePerLine()
    {
        var (vm, svc, clip, _) = Build();
        svc.Mobiles.AddRange(Enumerable.Range(0, ExportLimits.FetchPageSize + 7).Select(i => $"9{i:000000000}"));
        await vm.InitAsync();

        await vm.CopyAllCommand.ExecuteAsync(null);

        var lines = clip.Text!.Split(Environment.NewLine);
        Assert.Equal(ExportLimits.FetchPageSize + 7, lines.Length);
        Assert.Equal(svc.Mobiles, lines);
        Assert.Contains("Copied", vm.StatusMessage);
    }

    [Fact]
    public async Task CopyAll_WithoutExportPermission_DoesNothing()
    {
        // FakePermissions grants every action on a granted module, so "no export" = Sales not granted.
        var (noExport, svc2, clip2, _) = Build(superAdmin: false, storeId: "store-1");
        svc2.Mobiles.Add("9876543210");
        await noExport.InitAsync();
        await noExport.CopyAllCommand.ExecuteAsync(null);

        Assert.False(noExport.CanExport);
        Assert.Null(clip2.Text);
    }

    [Fact]
    public async Task ExportCsv_GoesThroughTheSharedEngine()
    {
        var (vm, _, _, exp) = Build();
        await vm.InitAsync();
        await vm.ExportCsvCommand.ExecuteAsync(null);
        Assert.Equal(new[] { ExportFileType.Csv }, exp.Calls);
    }
}
