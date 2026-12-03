using System.Linq;
using System.Windows;
using System.Windows.Input;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;

namespace POS.Client.Views.Sales;

/// <summary>
/// Small reusable prompt for the customer money is held against (name + 10-digit mobile).
/// Used when an amount stays on the customer's account, e.g. an exchange difference left
/// unpaid. Prefills from the loaded bill; walk-in bills start with a blank name.
/// </summary>
public partial class CustomerCaptureDialog : Window
{
    private readonly string _title;

    public CustomerCaptureResult? Result { get; private set; }

    public CustomerCaptureDialog(CustomerCaptureRequest request)
    {
        InitializeComponent();
        _title = request.Title;

        Title             = request.Title;
        CaptionText.Text  = request.Caption;
        AmountText.Text   = $"Rs. {request.Amount:N2}";
        HintText.Text     = request.Hint;
        OkButton.Content  = request.ConfirmText;
        NameBox.Text      = CreditCustomerRules.PrefillName(request.PrefillName);
        MobileBox.Text    = (request.PrefillMobile ?? string.Empty).Trim();

        Loaded += (_, _) =>
        {
            var focus = string.IsNullOrWhiteSpace(MobileBox.Text) ? MobileBox : NameBox;
            focus.Focus();
            focus.SelectAll();
        };
    }

    private void MobileBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        => e.Handled = !e.Text.All(char.IsDigit);

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        string mobile = MobileBox.Text.Trim();
        string name   = NameBox.Text.Trim();
        if (!CreditCustomerRules.IsValidMobile(mobile))
        {
            DialogService.Warning("Enter the customer's 10-digit mobile number (starts with 6-9).", _title);
            MobileBox.Focus();
            return;
        }
        if (!CreditCustomerRules.IsValidName(name))
        {
            DialogService.Warning("Enter the customer name.", _title);
            NameBox.Focus();
            return;
        }

        Result = new CustomerCaptureResult { Name = name, Mobile = mobile };
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)     { Cancel_Click(this, new RoutedEventArgs()); e.Handled = true; }
        else if (e.Key == Key.Enter) { Ok_Click(this, new RoutedEventArgs()); e.Handled = true; }
        base.OnPreviewKeyDown(e);
    }
}
