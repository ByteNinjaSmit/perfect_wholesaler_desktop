using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.Helpers;

namespace POS.Client.Views.Reports.Controls;

/// <summary>Read-only grid of a detailed account ledger (franchise branch statement and party statement).</summary>
public partial class DetailedLedgerGrid : UserControl
{
    /// <summary>Run with the clicked line on a double click or Enter.</summary>
    public static readonly DependencyProperty OpenRowCommandProperty = DependencyProperty.Register(
        nameof(OpenRowCommand), typeof(ICommand), typeof(DetailedLedgerGrid),
        new PropertyMetadata(null, (d, e) =>
            DataGridRowActivation.SetCommand(((DetailedLedgerGrid)d).Lines, (ICommand?)e.NewValue)));

    /// <summary>Shows ▸ / ▾ before the rows that open.</summary>
    public static readonly DependencyProperty ShowExpandMarkerProperty = DependencyProperty.Register(
        nameof(ShowExpandMarker), typeof(bool), typeof(DetailedLedgerGrid),
        new PropertyMetadata(false, (d, e) => ((DetailedLedgerGrid)d).MarkerColumn.Visibility =
            (bool)e.NewValue ? Visibility.Visible : Visibility.Collapsed));

    public DetailedLedgerGrid() => InitializeComponent();

    public ICommand? OpenRowCommand
    {
        get => (ICommand?)GetValue(OpenRowCommandProperty);
        set => SetValue(OpenRowCommandProperty, value);
    }

    public bool ShowExpandMarker
    {
        get => (bool)GetValue(ShowExpandMarkerProperty);
        set => SetValue(ShowExpandMarkerProperty, value);
    }
}
