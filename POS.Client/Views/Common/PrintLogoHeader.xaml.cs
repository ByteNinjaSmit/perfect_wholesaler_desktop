using System.Windows.Controls;
using System.Windows.Media;
using POS.Client.Helpers;

namespace POS.Client.Views.Common;

public partial class PrintLogoHeader : ContentControl
{
    public PrintLogoHeader() => InitializeComponent();

    /// <summary>Taken when the document is built, so preview, print and PDF show the same image.</summary>
    public ImageSource Logo { get; } = PrintBranding.Logo;
}
