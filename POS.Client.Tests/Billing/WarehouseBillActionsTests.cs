using System.Net;
using System.Net.Http;
using System.Text;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Tests.Reports;
using Xunit;

namespace POS.Client.Tests.Billing;

/// <summary>Warehouse Sale List row actions: WhatsApp resend, Cancel Bill, copy labels, Users scope label.</summary>
public class WarehouseBillActionsTests
{
    private const string ValidMobile = "9876543210";

    private static SaleInvoice Bill(string status = "confirmed", string paymentStatus = "unpaid", decimal paid = 0,
        string mobile = ValidMobile, string billType = "invoice") => new()
    {
        Id = "b1", BillNo = "1", Status = status, PaymentStatus = paymentStatus, PaidAmount = paid,
        CustomerMobile = mobile, BillType = billType, GrandTotal = 1000,
    };

    // ── Pure rules ──────────────────────────────────────────────

    [Fact]
    public void WhatsApp_needs_update_right_confirmed_invoice_and_valid_mobile()
    {
        Assert.True(WarehouseBillRules.CanSendWhatsApp(Bill(), canUpdate: true));
        Assert.False(WarehouseBillRules.CanSendWhatsApp(Bill(), canUpdate: false));
        Assert.False(WarehouseBillRules.CanSendWhatsApp(null, canUpdate: true));
        Assert.False(WarehouseBillRules.CanSendWhatsApp(Bill(mobile: ""), canUpdate: true));
        Assert.False(WarehouseBillRules.CanSendWhatsApp(Bill(mobile: "12345"), canUpdate: true));
        Assert.False(WarehouseBillRules.CanSendWhatsApp(Bill(status: "cancelled"), canUpdate: true));
        Assert.False(WarehouseBillRules.CanSendWhatsApp(Bill(billType: "estimate"), canUpdate: true));
        Assert.True(WarehouseBillRules.CanSendWhatsApp(Bill(mobile: "+91 98765-43210"), canUpdate: true));
    }

    [Fact]
    public void Cancel_needs_delete_right_and_an_unpaid_live_bill()
    {
        Assert.True(WarehouseBillRules.CanCancel(Bill(), canDelete: true));
        Assert.False(WarehouseBillRules.CanCancel(Bill(), canDelete: false));
        Assert.False(WarehouseBillRules.CanCancel(null, canDelete: true));
        Assert.False(WarehouseBillRules.CanCancel(Bill(status: "cancelled"), canDelete: true));
        Assert.False(WarehouseBillRules.CanCancel(Bill(paymentStatus: "paid", paid: 1000), canDelete: true));
        Assert.False(WarehouseBillRules.CanCancel(Bill(paymentStatus: "partial", paid: 400), canDelete: true));
    }

    [Fact]
    public void Copy_chooser_maps_to_labels()
    {
        Assert.Equal(new[] { PrintCopyLabels.Customer }, PrintCopySelection.LabelsFor(PrintCopyLabels.Customer));
        Assert.Equal(new[] { PrintCopyLabels.Office }, PrintCopySelection.LabelsFor(PrintCopyLabels.Office));
        Assert.Equal(new[] { PrintCopyLabels.Customer, PrintCopyLabels.Office }, PrintCopySelection.LabelsFor(PrintCopySelection.Both));
        Assert.Equal(new[] { PrintCopyLabels.Customer }, PrintCopySelection.LabelsFor(null));
    }

    [Fact]
    public void Print_title_carries_the_copy_label()
    {
        Assert.Equal("TAX INVOICE", new SalesPrintData().DocumentTitle);
        Assert.Equal("TAX INVOICE - OFFICE COPY", new SalesPrintData { CopyLabel = PrintCopyLabels.Office }.DocumentTitle);
    }

    [Fact]
    public void Users_screen_central_option_names_the_warehouse()
    {
        Assert.Contains("Central / Warehouse (no store)", UserScopeLabels.CentralOption);
        Assert.Contains("central users", UserScopeLabels.CentralScopeHint);
    }

    // ── View-model enablement (permission + selection) ──────────

    private static Models.UserInfo UserWith(bool update, bool delete) => new()
    {
        Role = "warehouse_operator",
        Permissions = { new ModulePermission { Module = AppModules.WarehouseSales, Read = true, Update = update, Delete = delete } },
    };

    [Fact]
    public async Task Operator_without_delete_cannot_cancel_but_can_send_whatsapp()
    {
        var api = new WarehouseSaleReportTests.FakeWarehouseApi();
        var vm = WarehouseSaleReportTests.CreateVm(api, UserWith(update: true, delete: false));
        await vm.InitAsync();
        vm.SelectedRow = new SaleInvoice { Id = "b1", BillNo = "1", CustomerMobile = ValidMobile };

        Assert.False(vm.CanCancelBill);
        Assert.False(vm.CancelBillCommand.CanExecute(null));
        Assert.True(vm.SendWhatsAppCommand.CanExecute(null));
    }

    [Fact]
    public async Task Manager_can_cancel_only_an_unpaid_bill()
    {
        var api = new WarehouseSaleReportTests.FakeWarehouseApi();
        var vm = WarehouseSaleReportTests.CreateVm(api, UserWith(update: true, delete: true));
        await vm.InitAsync();

        vm.SelectedRow = Bill();
        Assert.True(vm.CanCancelBill);
        Assert.True(vm.CancelBillCommand.CanExecute(null));

        vm.SelectedRow = Bill(paymentStatus: "partial", paid: 100);
        Assert.False(vm.CancelBillCommand.CanExecute(null));

        vm.SelectedRow = Bill(status: "cancelled");
        Assert.False(vm.CancelBillCommand.CanExecute(null));
    }

    [Fact]
    public async Task WhatsApp_is_disabled_without_a_valid_mobile_or_a_selection()
    {
        var vm = WarehouseSaleReportTests.CreateVm(new WarehouseSaleReportTests.FakeWarehouseApi(), UserWith(update: true, delete: true));
        await vm.InitAsync();

        vm.SelectedRow = null;
        Assert.False(vm.SendWhatsAppCommand.CanExecute(null));
        vm.SelectedRow = Bill(mobile: "");
        Assert.False(vm.SendWhatsAppCommand.CanExecute(null));
        vm.SelectedRow = Bill();
        Assert.True(vm.SendWhatsAppCommand.CanExecute(null));
    }

    [Fact]
    public async Task Read_only_user_cannot_send_whatsapp()
    {
        var vm = WarehouseSaleReportTests.CreateVm(new WarehouseSaleReportTests.FakeWarehouseApi(), UserWith(update: false, delete: false));
        await vm.InitAsync();
        vm.SelectedRow = Bill();
        Assert.False(vm.SendWhatsAppCommand.CanExecute(null));
    }

    // ── Request route ───────────────────────────────────────────

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<(HttpMethod Method, string Path)> Calls { get; } = new();
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public string Json { get; set; } = "{\"success\":true,\"message\":\"ok\",\"data\":{\"sent\":true,\"message\":\"Receipt sent\"}}";

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls.Add((request.Method, request.RequestUri!.PathAndQuery));
            return Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(Json, Encoding.UTF8, "application/json") });
        }
    }

    private sealed class Factory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false) { BaseAddress = new Uri("http://localhost/api/") };
    }

    [Fact]
    public async Task Resend_posts_to_the_warehouse_whatsapp_receipt_route()
    {
        var handler = new RecordingHandler();
        var result = await new WarehouseSalesService(new Factory(handler)).ResendWhatsAppReceiptAsync("abc 1");

        var call = Assert.Single(handler.Calls);
        Assert.Equal(HttpMethod.Post, call.Method);
        Assert.Equal("/api/warehouse-sales/abc%201/whatsapp-receipt", call.Path);
        Assert.True(result.Sent);
        Assert.Equal("Receipt sent", result.Message);
    }

    [Fact]
    public async Task Resend_surfaces_the_server_message_when_rejected()
    {
        var handler = new RecordingHandler
        {
            Status = HttpStatusCode.TooManyRequests,
            Json = "{\"success\":false,\"message\":\"A receipt was sent a moment ago.\"}",
        };
        var result = await new WarehouseSalesService(new Factory(handler)).ResendWhatsAppReceiptAsync("b1");

        Assert.False(result.Sent);
        Assert.Equal("A receipt was sent a moment ago.", result.Message);
    }
}
