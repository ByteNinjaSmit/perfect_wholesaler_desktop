using System.Windows;
using System.Windows.Input;
using POS.Client.ViewModels;

namespace POS.Client.Views.Common;

/// <summary>
/// Stand-alone receive-payment window (e.g. franchise credit). Hosts the shared
/// <see cref="SettlementPanel"/>; closes with <c>DialogResult = true</c> after a successful receipt.
/// </summary>
public partial class SettlementWindow : Window
{
    public SettlementWindow(SaleSettlementViewModel settlement, string title)
    {
        InitializeComponent();
        Title = title;
        Panel.DataContext = settlement;
        settlement.Settled += () => DialogResult = true;
        Loaded += async (_, _) => await settlement.LoadAsync();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { DialogResult = false; e.Handled = true; }
        base.OnPreviewKeyDown(e);
    }
}
