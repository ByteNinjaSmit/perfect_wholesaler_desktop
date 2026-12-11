using System.Text;
using System.Text.Json;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Tests.Help;
using POS.Client.ViewModels.Reports;
using Xunit;

namespace POS.Client.Tests.Reports;

public class FranchiseLedgerTests
{
    // The server contract of GET /franchise-sales/branches/:storeId/ledger.
    private const string Json = """
    { "seller": { "name": "Perfect Wholesaler" },
      "party": { "storeId": "s1", "name": "Alpha", "group": "Sundry Debtors", "mobile": "9000000000" },
      "period": { "from": "2026-11-01", "to": "2027-10-31" },
      "openingBalance": 1709.00,
      "vouchers": [
        { "date": "2026-11-05", "vchType": "Sales", "particulars": "(As Per Details)", "vchNo": "12", "refNo": "",
          "debit": 123808.00, "credit": 0, "balance": 125517.00, "billId": "b1",
          "breakup": [ { "label": "Discount On Sale", "amount": 15360.00, "side": "Dr" },
                       { "label": "Sales", "amount": 133272.00, "side": "Cr" },
                       { "label": "HALF GST", "amount": 2947.80, "side": "Cr" } ],
          "items": [ { "name": "Shirt", "qty": 96, "freeQty": 2, "unit": "pc", "rate": 185.00, "discountPercent": 12.5,
                       "taxPercent": 5, "taxAmount": 888.00, "value": 17760.00, "description": "" } ] },
        { "date": "2026-11-25", "vchType": "Receipt", "particulars": "HDFC BANK", "vchNo": "TXN-0042", "refNo": "",
          "debit": 0, "credit": 125000.00, "balance": 517.00 }
      ],
      "totals": { "debit": 123808.00, "credit": 125000.00 },
      "closingBalance": 517.00 }
    """;

    private static FranchiseLedger Parse() =>
        JsonSerializer.Deserialize<FranchiseLedger>(Json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

    private static (BranchStatementViewModel Vm, FakeStatementFranchiseService Svc) Build(bool headOffice = true)
    {
        var svc = new FakeStatementFranchiseService
        {
            Result = new FranchiseBranchStatement { Period = new FranchiseBranchStatementPeriod { From = "2026-11-01", To = "2027-10-31" } },
            Ledger = Parse(),
        };
        var perms = new FakePermissions(headOffice, AppModules.FranchiseSales, AppModules.Sales);
        var vm = new BranchStatementViewModel(svc, new NoopExporter(), perms, new FakeAuth(new UserInfo { Username = "u" }),
            new FranchiseBranchAccount { StoreId = "s1", StoreName = "Alpha" }, "fy1");
        return (vm, svc);
    }

    [Fact]
    public void Contract_json_deserialises()
    {
        var ledger = Parse();

        Assert.Equal(1709.00m, ledger.OpeningBalance);
        Assert.Equal(517.00m, ledger.ClosingBalance);
        Assert.Equal("Sundry Debtors", ledger.Party.Group);
        var sale = ledger.Vouchers[0];
        Assert.True(sale.HasDetails);
        Assert.Equal("05-11-2026", sale.DateText);
        Assert.Equal(3, sale.Breakup!.Count);
        Assert.Equal("96 pc + 2 free", sale.Items![0].QuantityText);
        Assert.False(ledger.Vouchers[1].HasDetails);
        Assert.Equal(ledger.ClosingBalance, ledger.OpeningBalance + ledger.Totals.Debit - ledger.Totals.Credit);
    }

    [Fact]
    public async Task Detailed_view_shows_the_server_ledger_figures_for_the_loaded_period()
    {
        var (vm, svc) = Build();
        await vm.LoadAsync();

        Assert.Equal((new DateTime(2026, 11, 1), new DateTime(2027, 10, 31)), svc.LedgerCalls.Single());
        Assert.True(vm.ShowLedger);
        Assert.False(vm.ShowSummary);
        Assert.Equal(2, vm.Vouchers.Count);
        Assert.Equal(1709.00m, vm.ShownOpening);
        Assert.Equal(123808.00m, vm.ShownDebit);
        Assert.Equal(125000.00m, vm.ShownCredit);
        Assert.Equal(517.00m, vm.ShownClosing);

        vm.IsDetailed = false;
        Assert.True(vm.ShowSummary);
        Assert.Equal(vm.Closing, vm.ShownClosing);
    }

    [Fact]
    public async Task Store_user_cannot_send_whatsapp_or_edit_the_old_balance()
    {
        var (vm, svc) = Build(headOffice: false);
        await vm.LoadAsync();
        var dialogShown = false;
        vm.EditOpeningBalance = current => { dialogShown = true; return current; };

        Assert.True(vm.ShowLedger);
        Assert.True(vm.CanSaveLedgerPdf);
        Assert.False(vm.CanSendLedgerWhatsApp);
        Assert.False(vm.CanEditOpeningBalance);
        await vm.EditOldBalanceCommand.ExecuteAsync(null);
        Assert.False(dialogShown);
        Assert.Empty(svc.SavedBalances);
    }

    [Fact]
    public async Task Head_office_saves_the_old_balance_and_reloads_the_ledger()
    {
        var (vm, svc) = Build();
        await vm.LoadAsync();
        vm.EditOpeningBalance = _ => new FranchiseOpeningBalance { Amount = 50m, AsOf = "2026-04-01" };

        Assert.True(vm.CanSendLedgerWhatsApp);
        await vm.EditOldBalanceCommand.ExecuteAsync(null);

        Assert.Equal(50m, svc.SavedBalances.Single().Amount);
        Assert.Equal(2, svc.LedgerCalls.Count);
    }

    [Theory]
    [InlineData("1,709.00", false, 1709.00)]
    [InlineData("500", true, -500)]
    [InlineData("0", true, 0)]
    public void Old_balance_input_signs_the_amount(string text, bool advance, double expected)
    {
        var today = new DateTime(2026, 12, 11);
        Assert.True(FranchiseOpeningBalance.TryCreate(text, advance, today, " note ", today, out var result, out _));
        Assert.Equal((decimal)expected, result.Amount);
        Assert.Equal("2026-12-11", result.AsOf);
        Assert.Equal("note", result.Note);
    }

    [Theory]
    [InlineData("-5")]
    [InlineData("1.234")]
    [InlineData("abc")]
    [InlineData("")]
    public void Old_balance_input_rejects_bad_amounts(string text)
    {
        var today = new DateTime(2026, 12, 11);
        Assert.False(FranchiseOpeningBalance.TryCreate(text, false, today, null, today, out _, out var error));
        Assert.Equal(FranchiseOpeningBalance.AmountMessage, error);
    }

    [Fact]
    public void Old_balance_input_needs_a_past_or_present_date()
    {
        var today = new DateTime(2026, 12, 11);
        Assert.False(FranchiseOpeningBalance.TryCreate("1", false, null, null, today, out _, out var missing));
        Assert.Equal(FranchiseOpeningBalance.DateMessage, missing);
        Assert.False(FranchiseOpeningBalance.TryCreate("1", false, today.AddDays(1), null, today, out _, out var future));
        Assert.Equal(FranchiseOpeningBalance.FutureDateMessage, future);
    }

    [Fact]
    public async Task Server_pdf_becomes_one_A4_print_page_per_pdf_page()
    {
        var paginator = await PdfPagesPaginator.CreateAsync(BlankA4Pdf(2));

        Assert.Equal(2, paginator.PageCount);
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                using var page = paginator.GetPage(1);
                Assert.Equal(PrintLayout.A4WidthDip, page.Size.Width);
                Assert.NotNull(page.Visual);
            }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
    }

    [Fact]
    public async Task Server_pdf_builds_a_print_preview()
    {
        var paginator = await PdfPagesPaginator.CreateAsync(BlankA4Pdf(2));
        var job = new PrintJob { Title = "Ledger", FileStem = "Ledger", Paper = PrintPaper.A4, Paginator = paginator };

        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                Assert.Equal(2, PrintOutput.RenderPreviewPages(job).Count);
                Assert.Same(System.Windows.Documents.DocumentPage.Missing, paginator.GetPage(int.MaxValue));
                Assert.Same(System.Windows.Documents.DocumentPage.Missing, paginator.GetPage(-1));
            }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
    }

    /// <summary>A minimal valid PDF with the given number of empty A4 pages.</summary>
    private static byte[] BlankA4Pdf(int pages)
    {
        var objects = new List<string>
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            $"<< /Type /Pages /Count {pages} /Kids [{string.Join(" ", Enumerable.Range(3, pages).Select(i => $"{i} 0 R"))}] >>",
        };
        objects.AddRange(Enumerable.Repeat("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] >>", pages));

        var pdf = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var i = 0; i < objects.Count; i++)
        {
            offsets.Add(pdf.Length);
            pdf.Append($"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }
        var xref = pdf.Length;
        pdf.Append($"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets) pdf.Append($"{offset:D10} 00000 n \n");
        pdf.Append($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF");
        return Encoding.ASCII.GetBytes(pdf.ToString());
    }
}
