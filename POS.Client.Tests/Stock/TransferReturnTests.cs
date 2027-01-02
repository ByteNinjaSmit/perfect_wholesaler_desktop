using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services;
using Xunit;

namespace POS.Client.Tests.Stock;

/// <summary>Return to warehouse: request, status, reading the new fields and the view model's rules.</summary>
[Collection(DialogHook.Collection)]
public sealed class TransferReturnTests : IDisposable
{
    private const string Refusal =
        "Cannot return: U.S LYCRA SHIRT has only 57 of 64 left at the store (the rest was sold or moved).";

    private readonly Func<string, string, bool>? _previous = DialogService.Interceptor;
    // The hook is process-wide: tests running beside this one report to it too, so each test looks for its own.
    private readonly System.Collections.Concurrent.ConcurrentQueue<(string Message, string Title)> _dialogs = new();

    public TransferReturnTests() =>
        DialogService.Interceptor = (message, title) => { _dialogs.Enqueue((message, title)); return false; };

    public void Dispose() => DialogService.Interceptor = _previous;

    private IEnumerable<string> Messages(string title) => _dialogs.Where(d => d.Title == title).Select(d => d.Message);

    // ── Service ────────────────────────────────────────────────────────

    private sealed class Handler : HttpMessageHandler, IHttpClientFactory
    {
        public List<(HttpMethod Method, string Path, string Body)> Calls { get; } = new();
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public string Json { get; set; } = "{\"success\":true,\"data\":{}}";

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false) { BaseAddress = new Uri("http://localhost/api/") };

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = request.Content == null ? string.Empty : await request.Content.ReadAsStringAsync(ct);
            Calls.Add((request.Method, request.RequestUri!.PathAndQuery, body));
            return new HttpResponseMessage(Status) { Content = new StringContent(Json, Encoding.UTF8, "application/json") };
        }
    }

    [Fact]
    public async Task Service_PatchesTheReturnRoute_WithTheReason()
    {
        var handler = new Handler();

        await new TransferService(handler).ReturnTransferAsync("t1", "Sent by mistake");

        var call = Assert.Single(handler.Calls);
        Assert.Equal(HttpMethod.Patch, call.Method);
        Assert.Equal("/api/transfers/t1/return", call.Path);
        Assert.Equal("{\"reason\":\"Sent by mistake\"}", call.Body);
    }

    [Fact]
    public async Task Service_KeepsTheServersRefusalWordForWord()
    {
        var handler = new Handler
        {
            Status = HttpStatusCode.BadRequest,
            Json = JsonSerializer.Serialize(new { success = false, message = Refusal }),
        };

        var error = await Assert.ThrowsAsync<HttpRequestException>(
            () => new TransferService(handler).ReturnTransferAsync("t1", "Sent by mistake"));

        Assert.Equal(Refusal, error.Message);
    }

    private static async Task<TransferDetail> Read(string fields)
    {
        var handler = new Handler
        {
            Json = "{\"success\":true,\"data\":{\"_id\":\"t1\",\"transferNo\":5" + fields + "}}",
        };
        return (await new TransferService(handler).GetTransferByIdAsync("t1"))!;
    }

    [Theory]
    [InlineData("\"returnedBy\":{\"_id\":\"u1\",\"name\":\"Asha\"}", "Asha")]
    [InlineData("\"returnedBy\":{\"_id\":\"u1\",\"username\":\"asha01\"}", "asha01")]
    [InlineData("\"returnedBy\":\"665f1c\"", "—")]
    [InlineData("\"returnedBy\":null", "—")]
    public async Task Detail_ReadsWhoReturned_InAnyShape(string returnedBy, string shown)
    {
        var detail = await Read(
            ",\"status\":\"returned\",\"returnedAt\":\"2027-01-02T06:30:00Z\",\"returnReason\":\"Wrong store\"," + returnedBy);

        Assert.True(detail.IsReturned);
        Assert.False(detail.CanReturn);
        Assert.Equal("Returned", detail.StatusLabel);
        Assert.Equal(shown, detail.ReturnedByName);
        Assert.Equal("Wrong store", detail.ReturnReasonText);
        Assert.Equal(new DateTime(2027, 1, 2, 6, 30, 0, DateTimeKind.Utc).ToLocalTime(), detail.ReturnedAt);
        Assert.NotEqual("—", detail.ReturnedDisplay);
    }

    [Theory]
    [InlineData("")]
    [InlineData(",\"returnedAt\":null,\"returnedBy\":null,\"returnReason\":null")]
    public async Task Detail_WithoutTheNewFields_ShowsDashes(string fields)
    {
        var detail = await Read(",\"status\":\"completed\"" + fields);

        Assert.True(detail.CanReturn);
        Assert.False(detail.IsReturned);
        Assert.Null(detail.ReturnedAt);
        Assert.Equal("—", detail.ReturnedByName);
        Assert.Equal("—", detail.ReturnedDisplay);
        Assert.Equal("—", detail.ReturnReasonText);
    }

    // ── Status ─────────────────────────────────────────────────────────

    [Theory]
    [InlineData("created", "Created", false)]
    [InlineData("dispatched", "Dispatched", false)]
    [InlineData("completed", "Completed", true)]
    [InlineData("cancelled", "Cancelled", false)]
    [InlineData("returned", "Returned", false)]
    [InlineData("something_new", "something_new", false)]
    public void Status_LabelAndReturnGate_AreTheSameOnRowAndDetail(string status, string label, bool canReturn)
    {
        var row = TransferSamples.Row("t1", 1, status);
        var detail = TransferSamples.Detail(status);

        Assert.Equal(label, row.StatusLabel);
        Assert.Equal(label, detail.StatusLabel);
        Assert.Equal(canReturn, row.CanReturn);
        Assert.Equal(canReturn, detail.CanReturn);
    }

    [Fact]
    public void ReturnedRow_HasNoOtherAction()
    {
        var row = TransferSamples.Row("t1", 1, TransferStatuses.Returned);

        Assert.False(row.CanDispatch || row.CanComplete || row.CanCancel || row.CanReturn);
    }

    [Fact]
    public void StatusFilter_OffersReturned()
    {
        var filters = TransferSamples.ViewModel(new(), TransferSamples.Permissions(AppRoles.SuperAdmin, null)).StatusFilters;

        Assert.Equal(new[] { "All", "Created", "Dispatched", "Completed", "Cancelled", "Returned" }, filters.Select(f => f.Label));
        Assert.Equal(new[] { null, "created", "dispatched", "completed", "cancelled", "returned" }, filters.Select(f => f.Value));
    }

    // ── View model ─────────────────────────────────────────────────────

    private static readonly TransferListItem Completed = TransferSamples.Row("t5", 5, TransferStatuses.Completed);

    [Fact]
    public async Task Return_SendsTheTrimmedReason_SaysSo_AndReloads()
    {
        var transfers = new FakeTransfers();
        var (inventory, stock) = WarehouseStockStub.Create();
        var vm = TransferSamples.ViewModel(transfers, TransferSamples.Permissions("warehouse_manager", null), inventory);
        vm.AskReturnReason = _ => "  Sent by mistake  ";

        await vm.ReturnToWarehouseCommand.ExecuteAsync(Completed);

        Assert.Equal(("t5", "Sent by mistake"), Assert.Single(transfers.Returns));
        Assert.Equal("Transfer #5 returned: 5 pcs are back in Central Warehouse.",
            Assert.Single(Messages(TransferReturnRules.Title)));
        Assert.Equal(1, transfers.HistoryLoads);
        Assert.Equal(1, stock.Searches);
        Assert.False(vm.IsBusy);
        Assert.False(vm.HasError);
    }

    [Fact]
    public async Task Return_FromTheDetailWindow_GoesTheSameWay()
    {
        var transfers = new FakeTransfers();
        var vm = TransferSamples.ViewModel(transfers, TransferSamples.Permissions(AppRoles.SuperAdmin, null));
        vm.AskReturnReason = _ => "Wrong store";

        Assert.True(await vm.ReturnToWarehouseAsync(TransferSamples.Detail(TransferStatuses.Completed)));

        Assert.Equal(("t5", "Wrong store"), Assert.Single(transfers.Returns));
        Assert.Equal("Transfer #5 returned: 64 pcs are back in Central Warehouse.",
            Assert.Single(Messages(TransferReturnRules.Title)));
    }

    [Fact]
    public async Task Refusal_ShowsTheServersMessage_AndChangesNothing()
    {
        var transfers = new FakeTransfers { ReturnFailure = new HttpRequestException(Refusal) };
        var (inventory, stock) = WarehouseStockStub.Create();
        var vm = TransferSamples.ViewModel(transfers, TransferSamples.Permissions(AppRoles.SuperAdmin, null), inventory);
        vm.AskReturnReason = _ => "Sent by mistake";

        Assert.False(await vm.ReturnToWarehouseAsync(Completed));

        Assert.Single(Messages("Error"), Refusal);
        Assert.Equal(Refusal, vm.ErrorMessage);
        Assert.Equal(0, transfers.HistoryLoads);
        Assert.Equal(0, stock.Searches);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task CancelledPrompt_SendsNothing()
    {
        var transfers = new FakeTransfers();
        var vm = TransferSamples.ViewModel(transfers, TransferSamples.Permissions(AppRoles.SuperAdmin, null));
        vm.AskReturnReason = _ => null;

        Assert.False(await vm.ReturnToWarehouseAsync(Completed));

        Assert.Empty(transfers.Returns);
        Assert.Empty(Messages(TransferReturnRules.Title));
        Assert.False(vm.HasError);
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("  ab  ", 0)]
    [InlineData("abc", 1)]
    [InlineData("200", 1)]
    [InlineData("201", 0)]
    public async Task Reason_MustBe3To200Characters(string reason, int posted)
    {
        if (int.TryParse(reason, out var length)) reason = new string('x', length);
        var transfers = new FakeTransfers();
        var vm = TransferSamples.ViewModel(transfers, TransferSamples.Permissions(AppRoles.SuperAdmin, null));
        vm.AskReturnReason = _ => reason;

        await vm.ReturnToWarehouseAsync(Completed);

        Assert.Equal(posted, transfers.Returns.Count);
        if (posted == 0) Assert.Equal("Enter a reason of 3 to 200 characters.", vm.ErrorMessage);
    }

    [Theory]
    [InlineData("warehouse_manager", null, false)]   // head office without the update right
    [InlineData("manager", "st1", true)]             // store user, even with the right
    public async Task UsersWhoMayNotReturn_AreNotEvenAsked(string role, string? storeId, bool update)
    {
        var transfers = new FakeTransfers();
        var vm = TransferSamples.ViewModel(transfers, TransferSamples.Permissions(role, storeId, update));
        var asked = false;
        vm.AskReturnReason = _ => { asked = true; return "Sent by mistake"; };

        Assert.False(vm.CanReturnTransfers);
        Assert.False(await vm.ReturnToWarehouseAsync(Completed));

        Assert.False(asked);
        Assert.Empty(transfers.Returns);
    }

    [Fact]
    public async Task ARowThatIsNotCompleted_IsNotReturned()
    {
        var transfers = new FakeTransfers();
        var vm = TransferSamples.ViewModel(transfers, TransferSamples.Permissions(AppRoles.SuperAdmin, null));
        vm.AskReturnReason = _ => "Sent by mistake";

        Assert.False(await vm.ReturnToWarehouseAsync(TransferSamples.Row("t6", 6, TransferStatuses.Returned)));
        Assert.False(await vm.ReturnToWarehouseAsync(null));

        Assert.Empty(transfers.Returns);
    }

    [Fact]
    public async Task ASecondClick_WhileTheFirstIsRunning_IsIgnored()
    {
        var transfers = new FakeTransfers { PendingReturn = new() };
        var vm = TransferSamples.ViewModel(transfers, TransferSamples.Permissions(AppRoles.SuperAdmin, null));
        var asked = 0;
        vm.AskReturnReason = _ => { asked++; return "Sent by mistake"; };

        var first = vm.ReturnToWarehouseAsync(Completed);
        Assert.False(await vm.ReturnToWarehouseAsync(Completed));
        transfers.PendingReturn.SetResult();

        Assert.True(await first);
        Assert.Equal(1, asked);
        Assert.Single(transfers.Returns);
    }

    [Fact]
    public void Question_NamesTransferPiecesStoreAndWarehouse()
    {
        var text = POS.Client.ViewModels.TransferStockViewModel.ReturnPrompt(TransferSamples.Detail(TransferStatuses.Completed));

        Assert.Contains("#5", text);
        Assert.Contains("64 pcs", text);
        Assert.Contains(TransferSamples.Store, text);
        Assert.Contains(TransferSamples.Warehouse, text);
    }
}
