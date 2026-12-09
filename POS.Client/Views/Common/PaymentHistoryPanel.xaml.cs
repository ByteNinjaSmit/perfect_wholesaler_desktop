using System.Windows.Controls;

namespace POS.Client.Views.Common;

/// <summary>Bill "Payments" section bound to a <c>PaymentHistorySummary</c>; shared by the franchise and purchase viewers.</summary>
public partial class PaymentHistoryPanel : UserControl
{
    public PaymentHistoryPanel() => InitializeComponent();
}
