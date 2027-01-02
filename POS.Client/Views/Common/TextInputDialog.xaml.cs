using System.Windows;
using POS.Client.Services;

namespace POS.Client.Views.Common;

/// <summary>
/// Reusable single-line text-input modal. Returns trimmed Value when DialogResult == true.
/// </summary>
public partial class TextInputDialog : Window
{
    private readonly int _minLength;

    public string Value { get; private set; } = string.Empty;

    /// <param name="minLength">Shortest accepted text after trimming.</param>
    /// <param name="maxLength">Longest text that can be typed; 0 = no limit.</param>
    public TextInputDialog(string title, string prompt, string initial = "",
        string okText = "OK", int minLength = 1, int maxLength = 0)
    {
        InitializeComponent();
        Title              = title;
        PromptText.Text    = prompt;
        OkButton.Content   = okText;
        _minLength         = minLength;
        InputBox.MaxLength = maxLength;
        InputBox.Text      = initial;
        Loaded += (_, _) => { InputBox.Focus(); InputBox.SelectAll(); };
    }

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        var text = InputBox.Text.Trim();
        if (string.IsNullOrEmpty(text))
        {
            DialogService.Warning("Value is required.", "Validation");
            return;
        }
        if (text.Length < _minLength)
        {
            DialogService.Warning($"Enter at least {_minLength} characters.", "Validation");
            return;
        }
        Value        = text;
        DialogResult = true;
    }
}
