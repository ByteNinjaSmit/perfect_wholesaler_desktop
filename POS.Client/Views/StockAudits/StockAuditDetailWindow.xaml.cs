using System.Windows;
using POS.Client.Models;

namespace POS.Client.Views.StockAudits;

public partial class StockAuditDetailWindow : Window
{
    public StockAuditDetailWindow(StockAudit audit)
    {
        InitializeComponent();
        TitleText.Text = $"🧾  {audit.RefNo} — {audit.LocationName}";
        MetaText.Text = $"Date: {audit.DateDisplay}   ·   {audit.AppliedLabel}\n" +
                        $"System {audit.TotalSystemQty:0.##}  →  Counted {audit.TotalCountedQty:0.##}  (variance {audit.TotalVarianceQty:+0.##;-0.##;0})\n" +
                        $"Shortage ₹ {audit.ShortageValue:N2}   ·   Excess ₹ {audit.ExcessValue:N2}   ·   Net ₹ {audit.NetVarianceValue:N2}" +
                        (string.IsNullOrWhiteSpace(audit.Notes) ? string.Empty : $"\nNotes: {audit.Notes}");
        ItemsGrid.ItemsSource = audit.Items;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
