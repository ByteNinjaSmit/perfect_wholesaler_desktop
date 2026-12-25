using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.ViewModels;

namespace POS.Client.Views.Inventory;

/// <summary>Right sidebar over the stock screen; its data context is a <see cref="ProductHistoryViewModel"/>.</summary>
public partial class ProductHistoryPanel : UserControl
{
    public ProductHistoryPanel()
    {
        InitializeComponent();
        // Keyboard focus moves in with the panel, so Esc closes it.
        IsVisibleChanged += (_, e) => { if (e.NewValue is true) CloseButton.Focus(); };
    }

    private void Scrim_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => Close();

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key != Key.Escape) return;
        Close();
        e.Handled = true;
    }

    private void Close() => (DataContext as ProductHistoryViewModel)?.CloseCommand.Execute(null);
}
