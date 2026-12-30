using System.Windows;
using System.Windows.Controls;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.ViewModels;
using POS.Client.Views.Cash;
using POS.Client.Views.Sales;
using POS.Client.Views.Settings;
using Xunit;

namespace POS.Client.Tests.Views;

/// <summary>The real Payment &amp; Save dialog and Cash &amp; Bank screen, built off-screen.</summary>
public class PaymentAndAccountViewsTests
{
    private static void WithDialog(string billType, bool supplier, Action<TextBox, TextBox, TextBox> act) => WpfStaHost.Run(() =>
    {
        var dialog = new PaymentSplitDialog(450m, billType: billType, isSupplierPayment: supplier);
        try
        {
            act((TextBox)dialog.FindName("CashAmountBox"), (TextBox)dialog.FindName("BankAmountBox"), (TextBox)dialog.FindName("CreditAmountBox"));
        }
        finally { dialog.Close(); }
    });

    private static void Type(TextBox box, string text)
    {
        box.Text = string.Empty;
        for (var i = 1; i <= text.Length; i++) box.Text = text[..i];
    }

    private static void AssertSplit(TextBox cash, TextBox upi, TextBox credit, decimal c, decimal u, decimal cr) =>
        Assert.Equal((c, u, cr), (decimal.Parse(cash.Text), decimal.Parse(upi.Text), decimal.Parse(credit.Text)));

    [Fact]
    public void Cash_bill_400_of_450_puts_50_in_upi() => WithDialog("Cash", false, (cash, upi, credit) =>
    {
        Type(cash, "400");
        Assert.Equal("400", cash.Text);   // the text being typed is never reformatted
        AssertSplit(cash, upi, credit, 400m, 50m, 0m);
    });

    [Fact]
    public void Upi_bill_400_of_450_puts_50_in_cash() => WithDialog("UPI", false, (cash, upi, credit) =>
    {
        Type(upi, "400");
        AssertSplit(cash, upi, credit, 50m, 400m, 0m);
    });

    [Fact]
    public void Credit_is_only_what_the_user_types() => WithDialog("Cash", false, (cash, upi, credit) =>
    {
        Type(credit, "50");
        AssertSplit(cash, upi, credit, 400m, 0m, 50m);
        Type(cash, "300");
        AssertSplit(cash, upi, credit, 300m, 100m, 50m);
        Type(cash, "3000");               // one zero too many: capped at the bill
        AssertSplit(cash, upi, credit, 450m, 0m, 0m);
        Type(cash, "300");                // corrected in the same edit: the typed credit is back
        AssertSplit(cash, upi, credit, 300m, 100m, 50m);
    });

    [Theory]
    [InlineData("Credit", false)]
    [InlineData("Credit", true)]
    public void Credit_bill_and_supplier_payment_leave_the_unpaid_rest_on_credit(string billType, bool supplier) =>
        WithDialog(billType, supplier, (cash, upi, credit) =>
        {
            Type(cash, "100");
            AssertSplit(cash, upi, credit, 100m, 0m, 350m);
        });

    [Fact]
    public void Cash_and_bank_screen_and_account_details_window_load() => WpfStaHost.Run(() =>
    {
        Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();
        var viewModel = new CashBankViewModel(null!, null!, null!, null!, null!, null!, null!);
        RecordDetails? shown = null;
        viewModel.DetailsRequested += d => shown = d;
        viewModel.ViewAccountCommand.Execute(new Account { Name = "HDFC", Type = "bank" });
        Assert.Equal("HDFC", shown!.Title);
        new RecordDetailsWindow(shown).Close();

        Assert.Same(viewModel, new CashBankView(new CashBankViewModel(null!, null!, null!, null!, null!, null!, null!)) { DataContext = viewModel }.DataContext);
    });
}
