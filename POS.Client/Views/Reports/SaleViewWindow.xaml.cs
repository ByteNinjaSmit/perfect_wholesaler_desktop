using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.Models;
using POS.Client.ViewModels;

namespace POS.Client.Views.Reports;

/// <summary>
/// Read-only viewer for a posted sale (Invoice tab). For an outstanding credit
/// invoice it also exposes a Settlement tab, backed by
/// <see cref="SaleSettlementViewModel"/>, to receive payment into Cash &amp; Bank.
/// </summary>
public partial class SaleViewWindow : Window
{
    private readonly SaleSettlementViewModel? _settlement;

    /// <summary>True when a settlement was recorded — host should refresh its list.</summary>
    public bool DidSettle { get; private set; }

    public SaleViewWindow(SaleDetail detail, SaleSettlementViewModel? settlement = null)
    {
        InitializeComponent();
        DataContext = detail;

        decimal grand = detail.Summary == null
            ? 0
            : (detail.Summary.GrandTotal > 0 ? detail.Summary.GrandTotal : detail.Summary.FinalAmount);
        GrandTotalText.Text = $"Total Bill: Rs. {grand:N2}";

        // The Settlement tab shows only for a confirmed invoice that still owes
        // money AND when the host supplied the settlement view model.
        if (settlement != null && detail.HasPendingDue)
        {
            _settlement = settlement;
            SettlementRoot.DataContext = settlement;
            settlement.Settled += OnSettled;
            Loaded += async (_, _) => await settlement.LoadAsync();
        }
        else
        {
            RootTabs.Items.Remove(SettlementTab);
        }
    }

    private void OnSettled()
    {
        DidSettle = true;
        Close();
    }

    private void FullDue_Click(object sender, RoutedEventArgs e)
    {
        if (_settlement != null) _settlement.Amount = _settlement.AmountDue;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Close(); e.Handled = true; }
        base.OnPreviewKeyDown(e);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
