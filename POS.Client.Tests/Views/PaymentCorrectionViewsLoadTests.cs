using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using POS.Client.Models;
using POS.Client.Tests.Billing;
using POS.Client.Tests.Cash;
using POS.Client.Tests.Help;
using POS.Client.Tests.Reports;
using POS.Client.ViewModels;
using POS.Client.Views.Cash;
using Xunit;
using static POS.Client.Tests.Cash.CorrectionTestData;

namespace POS.Client.Tests.Views;

/// <summary>The Change Bill Payments and Cash ↔ Online screens and windows, built and laid out off screen.</summary>
public class PaymentCorrectionViewsLoadTests
{
    private static FakeAuth Auth() => new(new UserInfo { StoreId = "s1", StoreName = "Sangamner" });

    private static void Layout(FrameworkElement element, double width, double height)
    {
        element.Measure(new Size(width, height));
        element.Arrange(new Rect(0, 0, width, height));
        element.UpdateLayout();
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) yield return match;
            foreach (var nested in Descendants<T>(child)) yield return nested;
        }
    }

    private static void InApp(Action action)
    {
        WpfStaHost.Drain(); // other view tests' queued bindings must not run inside this layout pass
        WpfStaHost.Run(() =>
        {
            Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();
            action();
        });
    }

    [Fact]
    public void Corrections_screen_shows_rows_with_the_change_button() => InApp(() =>
    {
        var service = new FakeCorrectionService
        {
            OnBills = (_, _) => Task.FromResult(new POS.Client.DTOs.PagedResponse<CorrectionBill>
            {
                Items = { Detail().Bill }, TotalCount = 1, PageSize = 25,
            }),
        };
        var vm = new PaymentCorrectionViewModel(service, new FakeStoreService(), Auth());
        var view = new PaymentCorrectionView(vm);
        vm.InitCommand.Execute(null);
        Layout(view, 1340, 650);

        Assert.Equal(2, Descendants<RadioButton>(view).Count());
        Assert.Contains(Descendants<Button>(view), b => b.Content as string == "✎ Change");
    });

    [Fact]
    public void Change_window_edits_through_the_boxes() => InApp(() =>
    {
        var vm = new PaymentCorrectionEditViewModel(new FakeCorrectionService(), "sale", "b1");
        var window = new PaymentCorrectionWindow(vm);
        vm.LoadCommand.Execute(null);
        var content = (FrameworkElement)window.Content;
        Layout(content, 880, 650);

        var amount = Assert.Single(Descendants<TextBox>(content), t => t.Text == "450.00" && !t.IsReadOnly);
        var picker = Assert.Single(Descendants<ComboBox>(content));
        Assert.Equal(Drawer, ((POS.Client.Helpers.AccountChoice)picker.SelectedItem).Id);

        foreach (var text in new[] { "4", "40", "400" }) amount.Text = text;
        Layout(content, 880, 650);

        Assert.Equal("400", amount.Text);
        var boxes = Descendants<TextBox>(content).Select(t => t.Text).ToList();
        Assert.Contains("50.00", boxes);
        Assert.Equal(2, Descendants<ComboBox>(content).Count(c => c.SelectedItem != null));
        Assert.Equal("₹ 0.00", ((TextBlock)window.FindName("CreditFigure")).Text);
        Assert.Contains("reason", ((TextBlock)window.FindName("ProblemText")).Text);
        Assert.False(((Button)window.FindName("SaveButton")).IsEnabled);

        vm.Reason = "Wrong payment mode";
        Layout(content, 880, 650);
        Assert.True(((Button)window.FindName("SaveButton")).IsEnabled);
    });

    [Fact]
    public void Exchange_screen_and_window_load() => InApp(() =>
    {
        var service = new FakeExchangeService();
        var screen = new CashExchangeViewModel(service, new FakeStoreService(), Auth(), new FakePermissions(true), new NoopExporter());
        var view = new CashExchangeView(screen);
        screen.InitCommand.Execute(null);
        Layout(view, 1340, 650);
        Assert.Contains(Descendants<TextBlock>(view), t => t.Text == "₹ 0.00");

        var form = new ExchangeFormViewModel(service, new FakeStoreService(), false, "s1", "Sangamner");
        var window = new ExchangeWindow(form);
        form.LoadCommand.Execute(null);
        var content = (FrameworkElement)window.Content;
        form.AmountText = "100";
        // The space left inside a 600x650 window: everything must fit without scrolling.
        Layout(content, 584, 610);
        Assert.Equal(0, ((ScrollViewer)window.FindName("BodyScroll")).ScrollableHeight);

        Assert.Equal("Cash in Hand:  ₹300.00  →  ₹200.00", ((TextBlock)window.FindName("CashPreviewText")).Text);
        Assert.True(((Button)window.FindName("SaveButton")).IsEnabled);
        Assert.True(((RadioButton)window.FindName("OnlineToCashCard")).IsChecked);
        ((RadioButton)window.FindName("CashToOnlineCard")).IsChecked = true;
        Assert.True(form.IsCashToOnline);
    });
}
