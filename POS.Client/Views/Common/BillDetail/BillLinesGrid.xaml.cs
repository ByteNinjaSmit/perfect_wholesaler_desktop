using System.Windows;
using System.Windows.Controls;
using POS.Client.Models.BillDetail;

namespace POS.Client.Views.Common.BillDetail;

/// <summary>Read-only item grid for <see cref="BillDetailWindow"/>; DataContext = the line list.</summary>
public partial class BillLinesGrid : UserControl
{
    public BillLinesGrid()
    {
        InitializeComponent();
        DataContextChanged += (_, e) => ShowUsedColumns(e.NewValue as IReadOnlyList<BillDetailLine>);
    }

    // Grid columns are not in the visual tree, so their visibility is set here rather than bound.
    private void ShowUsedColumns(IReadOnlyList<BillDetailLine>? lines)
    {
        if (lines == null) return;
        var used = BillLineColumns.From(lines);
        static Visibility Show(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

        FreeColumn.Visibility       = Show(used.Free);
        UnitColumn.Visibility       = Show(used.Unit);
        MrpColumn.Visibility        = Show(used.Mrp);
        DiscountColumn.Visibility   = Show(used.Discount);
        GstPercentColumn.Visibility = Show(used.GstPercent);
        TaxableColumn.Visibility    = Show(used.Taxable);
        GstColumn.Visibility        = Show(used.Gst);
    }
}
