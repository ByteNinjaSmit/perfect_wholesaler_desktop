using System.Windows;

namespace POS.Client.Views.Common;

/// <summary>
/// Reusable single-line text-input modal. Returns trimmed Value when DialogResult == true.
/// </summary>
public partial class TextInputDialog : Window
{
    public string Value { get; private set; } = string.Empty;

    public TextInputDialog(string title, string prompt, string initial = "")
    {
        InitializeComponent();
        Title           = title;
        PromptText.Text = prompt;
        InputBox.Text   = initial;
        Loaded += (_, _) => { InputBox.Focus(); InputBox.SelectAll(); };
    }

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        var text = InputBox.Text.Trim();
        if (string.IsNullOrEmpty(text))
        {
            MessageBox.Show("Value is required.", "Validation",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        Value        = text;
        DialogResult = true;
    }
}
