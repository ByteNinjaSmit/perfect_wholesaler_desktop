using System.Windows;
using System.Windows.Input;
using POS.Client.Models.BillDetail;

namespace POS.Client.Views.Common.BillDetail;

/// <summary>
/// Reusable read-only viewer for any saved bill (sale, purchase, franchise sale,
/// sale return, purchase return). Bound to a <see cref="BillDetailDocument"/> built by
/// the per-bill-type mappers. The only action is Close (button / Esc).
/// </summary>
public partial class BillDetailWindow : Window
{
    public BillDetailWindow(BillDetailDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        InitializeComponent();
        DataContext = document;
    }

    /// <summary>
    /// Opens the viewer modally, owned by the window hosting <paramref name="host"/>
    /// (falls back to the main window). One place for the screens' "eye" handlers.
    /// </summary>
    public static void ShowModal(BillDetailDocument document, DependencyObject? host)
    {
        var owner = (host != null ? GetWindow(host) : null) ?? Application.Current?.MainWindow;
        var window = new BillDetailWindow(document);
        if (owner != null && owner.IsLoaded) window.Owner = owner;
        window.ShowDialog();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Close(); e.Handled = true; return; }
        base.OnPreviewKeyDown(e);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
