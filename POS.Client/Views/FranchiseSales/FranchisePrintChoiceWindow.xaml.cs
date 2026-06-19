using System.Windows;
using System.Windows.Input;

namespace POS.Client.Views.FranchiseSales;

/// <summary>
/// After a franchise sale is saved, lets the operator choose which copies to print:
/// the warehouse Sale invoice, the store Purchase invoice, or both.
/// </summary>
public partial class FranchisePrintChoiceWindow : Window
{
    public bool PrintSale     { get; private set; }
    public bool PrintPurchase { get; private set; }

    public FranchisePrintChoiceWindow()
    {
        InitializeComponent();
    }

    private void Sale_Click(object sender, RoutedEventArgs e)
    {
        PrintSale = true;
        DialogResult = true;
    }

    private void Purchase_Click(object sender, RoutedEventArgs e)
    {
        PrintPurchase = true;
        DialogResult = true;
    }

    private void Both_Click(object sender, RoutedEventArgs e)
    {
        PrintSale = true;
        PrintPurchase = true;
        DialogResult = true;
    }

    private void Skip_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { DialogResult = false; e.Handled = true; }
        base.OnPreviewKeyDown(e);
    }
}
