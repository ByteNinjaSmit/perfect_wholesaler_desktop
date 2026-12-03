using System.Windows.Controls;

namespace POS.Client.Views.Common.BillDetail;

/// <summary>Read-only item grid for <see cref="BillDetailWindow"/>; DataContext = the line list.</summary>
public partial class BillLinesGrid : UserControl
{
    public BillLinesGrid() => InitializeComponent();
}
