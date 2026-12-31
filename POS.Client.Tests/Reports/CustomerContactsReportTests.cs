using System.Net.Http;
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

    /// <summary>Set to answer a request some other way (errors, slow replies, rich rows).</summary>
    public Func<ReportQuery, Task<CustomerContactsResult>>? Answer { get; set; }

    public Task<CustomerContactsResult> GetContactsAsync(ReportQuery query)
    {
        Queries.Add(query.Clone());
        if (Answer != null) return Answer(query);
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

internal sealed class FakeMessageDialogs : IMessageDialogService
{
    public List<IReadOnlyList<MessageRecipient>> Shown { get; } = new();
    public void Show(IReadOnlyList<MessageRecipient> recipients) => Shown.Add(recipients);
}

internal sealed class FakeStatements : IStatementNavigator
{
    public List<(string Id, string Name, string Mobile)> Opened { get; } = new();
    public void OpenCustomer(string customerId, string name, string mobile) => Opened.Add((customerId, name, mobile));
}

public class CustomerContactsReportTests
{
    private static (FakeMessageDialogs Messages, FakeStatements Statements) _last;

    private static (CustomerContactsReportViewModel Vm, FakeContactsService Svc, FakeClipboard Clip, NoopExporter Exp) Build(
        bool superAdmin = true, string? storeId = null, params string[] grantedModules)
    {
        var svc = new FakeContactsService();
        var clip = new FakeClipboard();
        var exp = new NoopExporter();
        var user = new UserInfo { Username = "u", StoreId = storeId, StoreName = storeId == null ? null : "Andheri" };
        _last = (new FakeMessageDialogs(), new FakeStatements());
        var vm = new CustomerContactsReportViewModel(svc, clip, _last.Messages, _last.Statements, new FakeFinancialYears(),
            new FakeStoreService(), new FakeAuth(user), new FakePermissions(superAdmin, grantedModules), exp);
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

    private static CustomerContactRow Person(string mobile, string name, decimal due = 0) => new()
    {
        Mobile = mobile, Name = name, CustomerId = "c-" + mobile, BillCount = 3, TotalAmount = 12500m, Due = due,
        LastBillNo = "124", LastSaleAt = new DateTime(2026, 12, 20), LastBillUrl = "https://example.test/i/abc",
        StoreName = "North Store",
    };

    private static CustomerContactsResult Page(params CustomerContactRow[] rows) => new()
    {
        Rows = rows.ToList(), Total = rows.Length, Page = 1, TotalPages = 1,
        Summary = new CustomerContactsSummary
        {
            Contacts = 40, Repeat = 12, Inactive = 5, Due = 2500, DueCount = 2, TotalAmount = 912500, WalkInBills = 586,
        },
    };

    [Fact]
    public void BuildUrl_SendsSegmentAndSort()
    {
        var url = CustomerContactsReportService.BuildUrl(new ReportQuery
            { Search = "Sunita & Sons", Segment = "due", Sort = "amount", Page = 1, PageSize = 50 });
        Assert.Equal("reports/customer-contacts?search=Sunita%20%26%20Sons&segment=due&sort=amount&page=1&limit=50", url);
    }

    [Fact]
    public async Task Tiles_WalkInLine_AndSegmentChips_ComeFromTheSummary()
    {
        var (vm, svc, _, _) = Build();
        svc.Answer = _ => Task.FromResult(Page(Person("9000000001", "Asha")));
        await vm.InitAsync();

        Assert.True(vm.HasSegments);
        Assert.Equal(new[] { "40", "12", "5", "₹ 9,12,500", "₹ 2,500" }, vm.Tiles.Select(t => t.Value));
        Assert.Equal("586 bills were made without a mobile number (walk-in).", vm.WalkInText);

        await vm.SelectSegmentCommand.ExecuteAsync("due");
        Assert.Equal("due", svc.Queries.Last().Segment);
        Assert.True(vm.Segments.Single(c => c.Value == "due").IsActive);
        Assert.True(vm.Tiles.Single(t => t.Caption == "Due").IsActive);

        vm.SelectedSort = vm.SortOptions.Single(o => o.Value == "name");
        Assert.Equal("name", svc.Queries.Last().Sort);

        await vm.ClearFiltersCommand.ExecuteAsync(null);
        Assert.Null(svc.Queries.Last().Segment);
        Assert.Null(svc.Queries.Last().Sort);
    }

    [Fact]
    public async Task OlderServer_ShowsDashes_AndHidesSegmentsAndStatement()
    {
        var (vm, _, _, _) = Build();
        var svc = (FakeContactsService)typeof(CustomerContactsReportViewModel)
            .GetField("_report", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(vm)!;
        svc.Mobiles.Add("9000000001");
        await vm.InitAsync();

        var row = Assert.Single(vm.Rows);
        Assert.Equal("-", row.NameText);
        Assert.Equal("-", row.StoreText);
        Assert.Equal("—", row.DueText);
        Assert.False(row.HasCustomer);
        Assert.False(vm.HasSegments);
        Assert.Equal("1", vm.Tiles[0].Value);
        Assert.Equal("—", vm.Tiles[1].Value);
        Assert.Equal(string.Empty, vm.WalkInText);
        vm.StatementCommand.Execute(row);
        Assert.Empty(_last.Statements.Opened);
    }

    [Fact]
    public async Task AFailedLoad_ShowsItsError_NotAnEmptyList()
    {
        var (vm, svc, _, _) = Build();
        svc.Answer = _ => throw new HttpRequestException("Server returned 500.");
        await vm.InitAsync();

        Assert.True(vm.State.HasError);
        Assert.False(vm.State.IsEmpty);
        Assert.Equal("Server returned 500.", vm.State.ErrorMessage);
        Assert.Empty(vm.Rows);
    }

    [Fact]
    public async Task ALateReply_OfAnOlderRequest_IsIgnored()
    {
        var (vm, svc, _, _) = Build();
        var slow = new TaskCompletionSource<CustomerContactsResult>();
        svc.Answer = q => q.Search == "slow" ? slow.Task : Task.FromResult(Page(Person("9000000002", "Newer")));

        vm.SearchText = "slow";
        var first = vm.ApplyFiltersAsync();
        vm.SearchText = "quick";
        await vm.ApplyFiltersAsync();
        slow.SetResult(Page(Person("9000000001", "Older")));
        await first;

        Assert.Equal("Newer", Assert.Single(vm.Rows).Name);
        Assert.False(vm.State.IsLoading);
    }

    [Fact]
    public async Task Ticks_SurviveReload_AndMessageSelectedCarriesEachPersonsDetails()
    {
        var (vm, svc, _, _) = Build();
        svc.Answer = q => Task.FromResult(q.Search == "b"
            ? Page(Person("9000000002", "Bala"))
            : Page(Person("9000000001", "Asha", 1500), Person("9000000003", "Chitra")));
        await vm.InitAsync();
        Assert.False(vm.MessageSelectedCommand.CanExecute(null));

        vm.Rows[0].IsSelected = true;
        vm.SearchText = "b";
        await vm.ApplyFiltersAsync();
        vm.AllOnPageSelected = true;
        vm.SearchText = string.Empty;
        await vm.ApplyFiltersAsync();

        Assert.Equal(2, vm.SelectedCount);
        Assert.True(vm.Rows[0].IsSelected);
        Assert.False(vm.AllOnPageSelected);
        vm.MessageSelectedCommand.Execute(null);

        var people = Assert.Single(_last.Messages.Shown);
        Assert.Equal(new[] { "Asha", "Bala" }, people.Select(p => p.Name));
        Assert.Equal(1500m, people[0].Due);
        Assert.Equal("124", people[0].LastBillNo);
        Assert.Equal("https://example.test/i/abc", people[0].BillLink);
        Assert.Equal("North Store", people[0].StoreName);
        Assert.Equal("c-9000000001", people[0].CustomerId);

        vm.ClearSelectionCommand.Execute(null);
        Assert.Equal(0, vm.SelectedCount);
        Assert.All(vm.Rows, r => Assert.False(r.IsSelected));
    }

    [Fact]
    public async Task RowActions_MessageStatementAndCopy_FollowPermissions()
    {
        var (vm, svc, clip, _) = Build();
        svc.Answer = _ => Task.FromResult(Page(Person("9000000001", "Asha")));
        await vm.InitAsync();

        vm.MessageCommand.Execute(vm.Rows[0]);
        vm.StatementCommand.Execute(vm.Rows[0]);
        vm.CopyNumberCommand.Execute(vm.Rows[0]);
        Assert.Single(_last.Messages.Shown);
        Assert.Equal(("c-9000000001", "Asha", "9000000001"), Assert.Single(_last.Statements.Opened));
        Assert.Equal("9000000001", clip.Text);

        // No Parties permission and no export: no statement, no copy.
        var (limited, svc2, clip2, _) = Build(superAdmin: false, storeId: "store-1");
        svc2.Answer = svc.Answer;
        await limited.InitAsync();
        limited.StatementCommand.Execute(limited.Rows[0]);
        limited.CopyNumberCommand.Execute(limited.Rows[0]);
        Assert.False(limited.CanViewStatement);
        Assert.Empty(_last.Statements.Opened);
        Assert.Null(clip2.Text);
    }

    [Fact]
    public async Task Export_CarriesEveryColumn_WithTheSegmentOnScreen()
    {
        var (vm, svc, _, _) = Build();
        svc.Answer = _ => Task.FromResult(Page(Person("9000000001", "Asha")));
        await vm.InitAsync();
        await vm.SelectSegmentCommand.ExecuteAsync("repeat");

        vm.BeginExport();
        await vm.FetchExportPageAsync(1, 500, CancellationToken.None);

        Assert.Equal("repeat", svc.Queries.Last().Segment);
        Assert.Equal(new[] { "Name", "Mobile", "Last bill no", "Last bill date", "Bills", "Total bought", "Due", "Store",
            "First bill date", "Last bill link" }, vm.ExportColumns.Select(c => c.Header));
    }
}
