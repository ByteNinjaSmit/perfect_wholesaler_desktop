using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using POS.Client.Models;

namespace POS.Client.Views.Sales;

/// <summary>
/// Modal dialog for selecting an inventory batch when adding a product to the POS sale.
/// Returns SelectedBatch = null when the user presses F4/Esc (server-side FIFO).
/// </summary>
public partial class BatchSelectDialog : Window
{
    // null  = user chose FIFO (Esc / F4)
    // non-null = user picked a specific batch
    public InventoryBatch? SelectedBatch { get; private set; }

    private readonly bool _isWholesale;
    private readonly List<BatchRow> _rows;

    public BatchSelectDialog(
        string productName,
        List<InventoryBatch> batches,
        bool isWholesale)
    {
        InitializeComponent();

        _isWholesale = isWholesale;
        ProductNameText.Text = productName;

        _rows = batches
            .Select((b, i) => new BatchRow(i + 1, b))
            .ToList();

        // Highlight the "active" selling-rate column header
        if (isWholesale)
        {
            WholesaleRateCol.HeaderStyle = MakeActiveHeaderStyle();
        }
        else
        {
            RetailRateCol.HeaderStyle = MakeActiveHeaderStyle();
        }

        if (_rows.Count == 0)
        {
            EmptyPanel.Visibility  = Visibility.Visible;
            BatchGrid.Visibility   = Visibility.Collapsed;
            SelectButton.IsEnabled = false;
            BatchCountText.Text    = "No active batches.";
        }
        else
        {
            BatchGrid.ItemsSource = _rows;
            BatchGrid.SelectedIndex = 0;
            BatchCountText.Text = $"{_rows.Count} batch{(_rows.Count != 1 ? "es" : "")} available";
        }

        Loaded += (_, _) =>
        {
            BatchGrid.Focus();
            if (_rows.Count > 0)
                FocusRow(0);
        };
    }

    // ── Keyboard: DataGrid KeyDown ──────────────────────────────────────
    private void BatchGrid_KeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter:
                CommitSelection();
                e.Handled = true;
                break;

            case Key.F4:
                ChooseFifo();
                e.Handled = true;
                break;

            case Key.Escape:
                ChooseFifo();
                e.Handled = true;
                break;
        }
    }

    // ── Mouse: double-click row ─────────────────────────────────────────
    private void BatchGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (BatchGrid.SelectedItem is BatchRow)
            CommitSelection();
    }

    // ── Row number tag on load ─────────────────────────────────────────
    private void BatchGrid_LoadingRow(object sender, DataGridRowEventArgs e)
    {
        // Row number already embedded in BatchRow.RowNo — nothing extra needed
    }

    // ── Footer buttons ─────────────────────────────────────────────────
    private void SelectButton_Click(object sender, RoutedEventArgs e) => CommitSelection();
    private void FifoButton_Click(object sender, RoutedEventArgs e)   => ChooseFifo();

    // ── Helpers ────────────────────────────────────────────────────────
    private void CommitSelection()
    {
        if (BatchGrid.SelectedItem is BatchRow row)
        {
            SelectedBatch = row.Source;
            DialogResult  = true;
        }
    }

    private void ChooseFifo()
    {
        SelectedBatch = null;   // server will FIFO
        DialogResult  = false;
    }

    private void FocusRow(int index)
    {
        BatchGrid.Dispatcher.BeginInvoke(() =>
        {
            BatchGrid.ScrollIntoView(BatchGrid.Items[index]);
            var row = (DataGridRow)BatchGrid.ItemContainerGenerator.ContainerFromIndex(index);
            row?.Focus();
        });
    }

    private static Style MakeActiveHeaderStyle()
    {
        var s = new Style(typeof(DataGridColumnHeader));
        s.Setters.Add(new Setter(BackgroundProperty,  new SolidColorBrush(Color.FromRgb(0x1A, 0x23, 0x7E))));
        s.Setters.Add(new Setter(ForegroundProperty,  new SolidColorBrush(Colors.White)));
        s.Setters.Add(new Setter(FontWeightProperty,  FontWeights.Bold));
        s.Setters.Add(new Setter(FontSizeProperty,    12.0));
        s.Setters.Add(new Setter(HeightProperty,      30.0));
        s.Setters.Add(new Setter(PaddingProperty,     new Thickness(8, 0, 8, 0)));
        return s;
    }

    // ── Inner row wrapper (adds 1-based row number) ────────────────────
    private sealed class BatchRow
    {
        public int            RowNo       { get; }
        public InventoryBatch Source      { get; }

        // Proxied properties for DataGrid binding
        public string  SupplierName   => Source.SupplierName;
        public string  BatchDateDisplay => Source.BatchDateDisplay;
        public decimal RemainingQty   => Source.RemainingQty;
        public decimal Mrp            => Source.Mrp;
        public decimal RetailRate     => Source.RetailRate;
        public decimal WholesaleRate  => Source.WholesaleRate;
        public decimal PurchaseRate   => Source.PurchaseRate;

        public BatchRow(int rowNo, InventoryBatch source)
        {
            RowNo  = rowNo;
            Source = source;
        }
    }
}
