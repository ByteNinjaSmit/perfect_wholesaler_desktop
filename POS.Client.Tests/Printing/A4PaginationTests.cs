using System.IO;
using System.Windows;
using System.Windows.Controls;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Tests.Views;
using POS.Client.Views.Purchase;
using POS.Client.Views.Sales;
using Xunit;
using Xunit.Abstractions;

namespace POS.Client.Tests.Printing;

public class A4PaginationTests
{
    private readonly ITestOutputHelper _out;
    public A4PaginationTests(ITestOutputHelper output) => _out = output;

    // ── pure planner ───────────────────────────────────────────────
    [Fact]
    public void Planner_keeps_a_short_bill_on_one_page()
    {
        var plan = A4PagePlanner.Plan(1123, 200, 300, 30, Enumerable.Repeat(30.0, 10).ToList());
        var only = Assert.Single(plan);
        Assert.True(only.IsLast);
        Assert.Equal(10, only.RowCount);
    }

    [Fact]
    public void Planner_splits_rows_across_pages_without_losing_or_splitting_any()
    {
        var rows = Enumerable.Repeat(31.0, 60).ToList();
        var plan = A4PagePlanner.Plan(1123, 220, 320, 30, rows);
        Assert.True(plan.Count > 1);
        Assert.Equal(60, plan.Sum(p => p.RowCount));
        Assert.True(plan[^1].IsLast && plan.Take(plan.Count - 1).All(p => !p.IsLast));
        Assert.True(plan[^1].RowCount >= 1);                                   // totals never sit alone
        int next = 0;
        foreach (var p in plan) { Assert.Equal(next, p.FirstRow); next += p.RowCount; }
        foreach (var p in plan)
        {
            double used = 220 + p.RowCount * 31.0 + (p.IsLast ? 320 : 30);
            Assert.True(used <= 1123.01, $"page uses {used}");
        }
    }

    [Fact]
    public void Planner_never_leaves_the_footer_alone_on_a_page()
    {
        // 26 rows fit without the footer but not with it: one row must move to the last page.
        var plan = A4PagePlanner.Plan(1000, 100, 150, 20, Enumerable.Repeat(30.0, 28).ToList());
        Assert.True(plan[^1].RowCount >= 1);
        Assert.Equal(28, plan.Sum(p => p.RowCount));
    }

    // ── real purchase / sale documents ─────────────────────────────
    private static PurchasePrintData Purchase(int lines, string name = "Premium Basmati Rice 25kg")
    {
        var d = new PurchasePrintData { FirmName = "Store A", SupplierName = "Warehouse", BillNo = "F101", GrandTotal = lines * 100m, TotalQty = lines };
        for (int i = 1; i <= lines; i++)
            d.Items.Add(new PurchaseInvoiceItem { No = i, ProductName = $"{name} #{i}", Qty = 1, Mrp = 120, RateWithGst = 100, TotalAmount = 100 });
        return d;
    }

    private const double OffScreen = -32000;

    /// <summary>
    /// Shows the preview window off-screen, so it is bound and laid out exactly as in the app (including its paged
    /// preview), runs <paramref name="assert"/> and closes it. The dispatcher is drained before and after showing so
    /// neither another test's pending work nor this window's own can land inside an assertion.
    /// </summary>
    private static void WithShownWindow<TWindow>(Func<TWindow> build, Action<TWindow> assert) where TWindow : Window
    {
        TWindow? window = null;
        WpfStaHost.Drain();
        WpfStaHost.Run(() =>
        {
            var res = System.Windows.Application.Current.Resources;
            if (res.Count == 0 && res.MergedDictionaries.Count == 0)
                System.Windows.Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();
            window = build();
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = window.Top = OffScreen;
            window.ShowInTaskbar = false;
            window.ShowActivated = false;
            window.Show();
        });
        try
        {
            WpfStaHost.Drain();   // Loaded + bindings
            WpfStaHost.Drain();   // work queued by Loaded (paged preview)
            WpfStaHost.Run(() => assert(window!));
        }
        finally { WpfStaHost.Run(() => window!.Close()); }
    }

    private static PurchaseInvoicePrintWindow PurchaseWindow(int lines, bool reportPreview = true)
        => new(Purchase(lines), autoPrint: false, reportPreview: reportPreview);

    /// <summary>Sheets shown by the on-screen preview's overlay (0 = the live one-sheet document, no overlay).</summary>
    private static int PreviewSheets(Panel host)
        => host.Children.OfType<Border>().Select(b => b.Child).OfType<StackPanel>().Sum(p => p.Children.Count);

    [Fact]
    public void Long_purchase_invoice_paginates_fits_the_page_and_the_pdf_has_all_pages()
    {
        WithShownWindow(() => PurchaseWindow(60), window =>
        {
            var root = (FrameworkElement)window.FindName("PrintRoot");
            var pag = A4BillPaginator.Create(root);
            _out.WriteLine($"60 lines: pages={pag.PageCount}, plan=[{string.Join(", ", pag.Plan.Select(p => $"{p.FirstRow}+{p.RowCount}{(p.IsLast ? "L" : "")}"))}]");
            Assert.True(pag.PageCount > 1);
            Assert.Equal(60, pag.Plan.Sum(p => p.RowCount));

            var page = new Rect(0, 0, PrintLayout.A4WidthDip, PrintLayout.A4HeightDip);
            for (int i = 0; i < pag.PageCount; i++)
            {
                var c = pag.ContentRect(i);
                _out.WriteLine($"  page {i + 1}: content {c.Width:F1} x {c.Height:F1} at ({c.X:F0},{c.Y:F0}) of {page.Width} x {page.Height}");
                Assert.True(page.Contains(c), $"page {i + 1} content {c} exceeds {page}");
                using var dp = pag.GetPage(i);
                Assert.Equal(page.Size, dp.Size);
            }


            // Printer with hardware margins (imageable area tighter than the sheet): scaled so nothing is clipped.
            var printable = new Rect(15, 15, 720, 1060);
            var scaled = A4BillPaginator.Create(root, printable);
            Assert.True(scaled.Fit < 1.0);
            for (int i = 0; i < scaled.PageCount; i++)
            {
                var c = scaled.ContentRect(i);
                _out.WriteLine($"  imageable 720x1060: page {i + 1} content {c.Width:F1} x {c.Height:F1}, fit {scaled.Fit:F3}, right={c.Right:F1}/{printable.Right}, bottom={c.Bottom:F1}/{printable.Bottom}");
                Assert.True(c.Right <= printable.Right + 0.01 && c.Bottom <= printable.Bottom + 0.01, $"clipped: {c}");
            }

            // Same pagination on screen, in the preview images and in the PDF.
            Assert.Equal(pag.PageCount, PreviewSheets((Panel)window.FindName("PreviewHost")));
            var job = new PrintJob { Title = "t", FileStem = "t", Paper = PrintPaper.A4, Root = root, NoDialog = true };
            Assert.Equal(pag.PageCount, PrintOutput.RenderPreviewPages(job).Count);
            var pdf = Path.Combine(Path.GetTempPath(), $"pw_a4_{Guid.NewGuid():N}.pdf");
            try
            {
                PrintOutput.SavePdfTo(job, pdf);
                var text = System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(pdf));
                Assert.Contains($"/Count {pag.PageCount}", text);
                _out.WriteLine($"  PDF bytes={new FileInfo(pdf).Length}, /Count {pag.PageCount}");
            }
            finally { File.Delete(pdf); }
        });
    }

    [Fact]
    public void Short_purchase_invoice_stays_a_single_page()
        => WithShownWindow(() => PurchaseWindow(5), window =>
        {
            Assert.Equal(1, A4BillPaginator.Create((FrameworkElement)window.FindName("PrintRoot")).PageCount);
            Assert.Equal(0, PreviewSheets((Panel)window.FindName("PreviewHost")));
        });

    [Fact]
    public void Report_preview_footer_has_exactly_save_to_pdf_and_print()
    {
        static List<string> Visible(Window w) => new[] { "SavePdfButton", "PrintButton", "CloseButton" }
            .Select(n => (Button)w.FindName(n)).Where(b => b.Visibility == Visibility.Visible)
            .Select(b => (string)b.Content).ToList();

        WithShownWindow(() => PurchaseWindow(2), w => Assert.Equal(new[] { "Save to PDF", "Print" }, Visible(w)));
        WithShownWindow(() => PurchaseWindow(2, reportPreview: false), w => Assert.Equal(3, Visible(w).Count));   // billing unchanged
    }

    [Fact]
    public void Franchise_sale_copy_renders_as_a_paginated_a4_invoice_with_a_payments_block()
    {
            var detail = new SaleDetail
            {
                BillNo = "F11", PaidAmount = 800m, PaymentStatus = "partial",
                Summary = new SaleSummaryNested { GrandTotal = 1000m },
            };
            detail.PaymentLegs.Add(new FranchisePaymentLeg { Method = "cash", AccountType = "cash", AccountName = "Main Cash", Amount = 500m, Date = new DateTime(2026, 12, 1) });
            detail.PaymentLegs.Add(new FranchisePaymentLeg { Method = "upi", AccountType = "upi", AccountName = "Shop UPI", Amount = 300m, Date = new DateTime(2026, 12, 2) });
            for (int i = 1; i <= 45; i++)
                detail.Items.Add(new SaleDetailItem { ProductName = $"Item {i}", Qty = 1, TotalAmount = 10 });

            var data = FranchisePrintFactory.BuildSalePrint(detail, "Warehouse", "Branch A");
            Assert.True(data.HasPayments);
            Assert.Equal("Hybrid: Cash 500.00 + UPI 300.00 + Credit 200.00", data.Payments!.TenderSummary);
            Assert.True(data.Payments.IsHybrid);

            var purchase = FranchisePrintFactory.BuildPurchasePrint(detail, "Warehouse", "Branch A");
            Assert.True(purchase.HasPayments);

        WithShownWindow(() => new SalesInvoicePrintWindow(data, autoPrint: false, reportPreview: true, forceA4: true), win =>
        {
            Assert.Contains("Sale Invoice (A4)", win.Title);
            var host = (Grid)((ScrollViewer)((Border)win.FindName("AltHost")).Child).Content;
            var pag = A4BillPaginator.Create(((SaleInvoiceA4Document)host.Children[0]).Root);
            Assert.True(pag.PageCount > 1, $"pages={pag.PageCount}");
            Assert.Equal(pag.PageCount, PreviewSheets(host));
            _out.WriteLine($"Franchise A4 sale, 45 lines: pages={pag.PageCount}");
        });
    }

    [Fact]
    public void Bills_without_payment_legs_keep_the_block_hidden()
    {
        Assert.False(new SalesPrintData().HasPayments);
        Assert.False(new PurchasePrintData { Payments = PaymentHistorySummary.Build(100m, 0m, null, null) }.HasPayments);
    }
}
