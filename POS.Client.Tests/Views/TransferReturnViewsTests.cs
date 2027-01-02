using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Stock;
using POS.Client.ViewModels;
using POS.Client.Views.Common;
using POS.Client.Views.Transfers;
using Xunit;
using static POS.Client.Tests.Views.DataGridFitterTests;

namespace POS.Client.Tests.Views;

/// <summary>Transfer Stock history and the transfer window with "Return to warehouse", shown off screen.</summary>
[Collection(DialogHook.Collection)]
public class TransferReturnViewsTests
{
    private const string ReturnRow = "↩ Return";

    // ── History grid at 1280 ───────────────────────────────────────────

    private static (FittedViewHost Host, TransferStockViewModel Vm) History(IPermissionService permissions, decimal firstQty = 5)
    {
        var transfers = new FakeTransfers();
        transfers.Rows.AddRange(new[]
        {
            TransferSamples.Row("t7", 7, TransferStatuses.Completed, firstQty),
            TransferSamples.Row("t6", 6, TransferStatuses.Returned, 64),
            TransferSamples.Row("t5", 5, TransferStatuses.Completed, 1250),
            TransferSamples.Row("t4", 4, TransferStatuses.Cancelled),
            TransferSamples.Row("t3", 3, TransferStatuses.Dispatched),
        });
        var (inventory, stock) = WarehouseStockStub.Create();
        stock.Items.Add(new InventoryItem
        {
            Id = "i1", AvailableQty = 120, Quantity = 120,
            Product = new InventoryProduct { Id = "p1", Name = "U.S LYCRA SHIRT", Unit = "pcs" },
        });

        TransferStockViewModel vm = null!;
        var host = new FittedViewHost(() =>
        {
            vm = TransferSamples.ViewModel(transfers, permissions, inventory);
            return new TransferStockView(vm);
        }, 1280, 900);
        return (host, vm);
    }

    private static List<Button> Buttons(FittedViewHost host, string content) =>
        Descendants<Button>(host.Frame).Where(b => b.IsVisible && b.Content as string == content).ToList();

    private static DataGrid HistoryGrid(FittedViewHost host) =>
        VisibleGrids(host).Single(g => g.Items.OfType<TransferListItem>().Any());

    [Fact]
    public void History_At1280_OffersReturnOnCompletedRows_AndFits()
    {
        var (host, vm) = History(TransferSamples.Permissions(AppRoles.SuperAdmin, null));
        using var shown = host;
        host.Do(() =>
        {
            Assert.False(vm.HasError, vm.ErrorMessage);
            var grid = HistoryGrid(host);
            var buttons = Buttons(host, ReturnRow);
            Assert.Equal(new[] { "t7", "t5" }, buttons.Select(b => ((TransferListItem)b.DataContext).Id));
            Assert.All(buttons, b =>
            {
                Assert.Same(vm.ReturnToWarehouseCommand, b.Command);
                Assert.Same(b.DataContext, b.CommandParameter);
                Assert.True(b.ActualWidth + 1 >= b.DesiredSize.Width - b.Margin.Left, "button is cut");
            });
            Assert.Contains(Descendants<TextBlock>(grid), t => t.IsVisible && t.Text == "Returned");
            AssertNoHorizontalScroll(grid);
            AssertFiguresWhole(grid);
            ViewPicture.Save(host.Frame, "history-1280");
        });
    }

    [Theory]
    [InlineData("manager", "st1", true)]
    [InlineData("warehouse_manager", null, false)]
    public void History_HidesReturn_FromUsersWhoMayNot(string role, string? storeId, bool update)
    {
        var (host, _) = History(TransferSamples.Permissions(role, storeId, update));
        using var shown = host;
        host.Do(() =>
        {
            Assert.Equal(5, HistoryGrid(host).Items.Count);
            Assert.Equal(5, Buttons(host, "👁 View").Count);
            Assert.Empty(Buttons(host, ReturnRow));
        });
    }

    // ── Transfer window ────────────────────────────────────────────────

    /// <summary>Shows the window off screen at its own size, runs <paramref name="check"/>, closes it.</summary>
    internal static void Show(Func<Window> build, Action<Window> check, string? picture = null)
    {
        WpfStaHost.Drain();
        Window window = null!;
        var closed = false;
        WpfStaHost.Run(() =>
        {
            POS.Client.Helpers.DataGridFitter.Attach();
            Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();
            window = build();
            window.Closed += (_, _) => closed = true;
            // Without a frame, sized to the room a framed window leaves its content.
            window.WindowStyle = WindowStyle.None;
            window.ResizeMode = ResizeMode.NoResize;
            if (window.SizeToContent == SizeToContent.Manual)
            {
                window.Width -= SystemParameters.ResizeFrameVerticalBorderWidth * 2;
                window.Height -= SystemParameters.WindowCaptionHeight + SystemParameters.ResizeFrameHorizontalBorderHeight * 2;
            }
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = -8000;
            window.Top = -8000;
            window.ShowActivated = false;
            window.ShowInTaskbar = false;
            window.Show();
        });
        try
        {
            FittedViewHost.Settle();
            WpfStaHost.Run(() =>
            {
                if (picture != null) ViewPicture.Save(window, picture);
                check(window);
            });
        }
        finally
        {
            FittedViewHost.Settle();
            if (!closed) WpfStaHost.Run(window.Close);
            WpfStaHost.Drain();
        }
    }

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private static bool Shows(Window window, string text) =>
        Descendants<TextBlock>(window).Any(t => t.IsVisible && t.Text == text);

    // Nothing of the footer's buttons or the hint is cut or covered.
    private static void AssertFooterFits(Window window)
    {
        var hint = (TextBlock)window.FindName("HintText");
        var button = (Button)window.FindName("ReturnButton");
        if (!button.IsVisible) return;
        var hintRight = hint.TranslatePoint(new Point(hint.ActualWidth, 0), window).X;
        var buttonLeft = button.TranslatePoint(new Point(0, 0), window).X;
        var close = Descendants<Button>(window).Single(b => b.Content as string == "Close");
        Assert.True(hintRight <= buttonLeft, $"hint ends at {hintRight:0}, button starts at {buttonLeft:0}");
        Assert.True(close.TranslatePoint(new Point(close.ActualWidth, 0), window).X <= window.ActualWidth, "Close is cut");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CompletedTransfer_ReturnButton_ClosesOnlyWhenReturned(bool returned)
    {
        var asked = 0;
        var closed = false;
        Show(() =>
        {
            var window = new TransferDetailWindow(TransferSamples.Detail(TransferStatuses.Completed),
                () => { asked++; return Task.FromResult(returned); });
            window.Closed += (_, _) => closed = true;
            return window;
        },
        window =>
        {
            var button = (Button)window.FindName("ReturnButton");
            Assert.True(button.IsVisible);
            Assert.True(Shows(window, "Sent by mistake? Return to warehouse puts all the goods back."));
            Assert.False(Shows(window, "Returned By"));
            AssertFooterFits(window);

            Click(button);

            Assert.Equal(1, asked);
            Assert.Equal(returned, closed);
            if (!returned) Assert.True(button.IsEnabled);
        }, returned ? "detail-completed-1280" : null);
    }

    [Theory]
    [InlineData(TransferStatuses.Completed, false)]    // may not return
    [InlineData(TransferStatuses.Dispatched, true)]
    [InlineData(TransferStatuses.Returned, true)]
    public void NoReturnButton_UnlessCompletedAndAllowed(string status, bool allowed)
    {
        Show(() => new TransferDetailWindow(TransferSamples.Detail(status),
                allowed ? () => Task.FromResult(true) : null),
            window =>
            {
                Assert.False(((Button)window.FindName("ReturnButton")).IsVisible);
                Assert.True(Shows(window, "View only — this transfer cannot be edited here."));
            });
    }

    [Fact]
    public void ReturnedTransfer_ShowsWhoWhenAndWhy()
    {
        var detail = TransferSamples.Detail(TransferStatuses.Returned);
        detail.ReturnedAt = new DateTime(2027, 1, 2, 12, 5, 0, DateTimeKind.Local);
        detail.ReturnedBy = new UserRef { Id = "u1", Name = "Head Office Admin" };
        detail.ReturnReason = "Sent to the wrong branch by mistake. These shirts were meant for the warehouse sale, "
                              + "so everything comes back and will be sent again next week.";

        Show(() => new TransferDetailWindow(detail), window =>
        {
            foreach (var text in new[] { "Returned", "Returned By", "Head Office Admin", "02-Jan-2027 12:05 PM", detail.ReturnReason })
                Assert.True(Shows(window, text), text);
            var grid = (DataGrid)window.FindName("ItemsGrid");
            Assert.True(grid.ActualHeight > 100, $"items have only {grid.ActualHeight:0} px");
        }, "detail-returned-1280");
    }

    [Fact]
    public void ReasonDialog_WrapsTheQuestion_AndRefusesAShortReason()
    {
        var previous = DialogService.Interceptor;
        // Other view tests may report their own errors to this process-wide hook meanwhile.
        var messages = new System.Collections.Concurrent.ConcurrentQueue<string>();
        DialogService.Interceptor = (message, title) =>
        {
            if (title == "Validation") messages.Enqueue(message);
            return false;
        };
        try
        {
            var question = TransferStockViewModel.ReturnPrompt(TransferSamples.Detail(TransferStatuses.Completed));
            Show(() => new TextInputDialog(TransferReturnRules.Title, question, okText: "Return",
                    minLength: TransferReturnRules.MinReasonLength, maxLength: TransferReturnRules.MaxReasonLength),
                window =>
                {
                    var input = (TextBox)window.FindName("InputBox");
                    var ok = (Button)window.FindName("OkButton");
                    Assert.Equal("Return", ok.Content);
                    Assert.Equal(200, input.MaxLength);
                    var prompt = (TextBlock)window.FindName("PromptText");
                    Assert.True(prompt.ActualWidth <= window.ActualWidth, "question is cut");

                    input.Text = " ab ";
                    Click(ok);
                }, "return-prompt");

            Assert.Equal("Enter at least 3 characters.", Assert.Single(messages));
        }
        finally { DialogService.Interceptor = previous; }
    }
}
