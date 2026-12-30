using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using POS.Client.Models;
using POS.Client.Views.Sales;
using Xunit;

namespace POS.Client.Tests.Views;

/// <summary>Payment &amp; Save with a very long account name: nothing may leave the window.</summary>
public class PaymentDialogLayoutTests
{
    private const string LongName = "PERFECT WHOLESALER LEDIES WEAR AND KIDS CURRENT ACCOUNT MAIN"; // 60 characters

    private static List<Account> Accounts() => new()
    {
        new() { Id = "c1", Type = "cash", Name = LongName, CurrentBalance = 9999999m },
        new() { Id = "b1", Type = "bank", Name = LongName, AccountNumber = "000111192", CurrentBalance = 9999999m },
    };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LongAccountName_KeepsLabelsCombosAndTotalsInsideTheWindow(bool supplier)
    {
        Assert.Equal(60, LongName.Length);
        WpfStaHost.Drain();
        WpfStaHost.Run(() =>
        {
            var dialog = new PaymentSplitDialog(9999999m, triggerPrint: true, isSupplierPayment: supplier,
                accountLoader: _ => Task.FromResult(new LookupResult<List<Account>>(Accounts(), false, null)))
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -6000, Top = -6000, ShowActivated = false,
            };
            try
            {
                dialog.Show();
                dialog.UpdateLayout();
                var client = (FrameworkElement)VisualTreeHelper.GetChild(dialog, 0);
                var window = new Rect(0, 0, client.ActualWidth, client.ActualHeight);
                Rect Bounds(FrameworkElement e) => e.TransformToAncestor(client).TransformBounds(new Rect(e.RenderSize));
                void Inside(FrameworkElement e, string what) =>
                    Assert.True(window.Contains(Bounds(e)) && e.ActualWidth > 0, $"{what} at {Bounds(e)} is outside {window}");

                var texts = Descendants<TextBlock>(dialog).ToList();
                var cashCombo = (ComboBox)dialog.FindName("CashAccountCombo");
                var bankCombo = (ComboBox)dialog.FindName("BankAccountCombo");
                Assert.Equal("b1", ((Account)bankCombo.SelectedItem).Id);

                foreach (var label in new[] { "Cash", "UPI", "Credit" })
                {
                    var text = texts.Single(t => t.Text == label);
                    Inside(text, label);
                    Assert.True(Bounds(text).Right <= Bounds(cashCombo).Left, $"{label} is under the account picker");
                }
                Inside(cashCombo, "cash account");
                Inside(bankCombo, "bank account");
                foreach (var name in new[] { "CashAmountBox", "BankAmountBox", "CreditAmountBox", "PrintCountBox" })
                    Inside((FrameworkElement)dialog.FindName(name), name);

                var totals = new[] { "TotalPaymentText", "TotalReceiveText", "TotalPendingText" }
                    .Select(n => (TextBlock)dialog.FindName(n)).ToList();
                foreach (var total in totals)
                {
                    Inside(total, total.Name);
                    // The whole amount fits its box (no clipping).
                    total.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    var box = (FrameworkElement)VisualTreeHelper.GetParent(total);
                    Assert.True(total.DesiredSize.Width <= box.ActualWidth, $"{total.Name} is wider than its box");
                }
                dialog.UpdateLayout();
                Assert.True(Bounds(totals[0]).Right < Bounds(totals[1]).Left && Bounds(totals[1]).Right < Bounds(totals[2]).Left);

                // The long name ends in an ellipsis inside the picker; the tooltip carries it in full.
                var shown = Descendants<TextBlock>(bankCombo).Single(t => t.Text.StartsWith(LongName, StringComparison.Ordinal));
                Assert.Equal(TextTrimming.CharacterEllipsis, shown.TextTrimming);
                Assert.True(Bounds(shown).Right <= Bounds(bankCombo).Right, "the name runs out of the picker");
                var tip = (string)(supplier ? ((FrameworkElement)VisualTreeHelper.GetParent(shown)).ToolTip : shown.ToolTip);
                Assert.Contains(LongName, tip);
                if (supplier)
                {
                    // Only the name gives way: the balance stays whole.
                    var balance = Descendants<TextBlock>(bankCombo).Single(t => t.Text.StartsWith(" · ₹", StringComparison.Ordinal));
                    Inside(balance, "balance");
                    Assert.True(Bounds(balance).Right <= Bounds(bankCombo).Right);
                }
            }
            finally { dialog.Close(); }
        });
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
}
