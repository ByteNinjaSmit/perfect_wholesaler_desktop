using System.Windows.Controls;

namespace POS.Client.Views.Common;

/// <summary>Account + amount rows of a split settlement, shared by every screen that moves money in legs.</summary>
public partial class SettlementLegsEditor : UserControl
{
    public SettlementLegsEditor() => InitializeComponent();
}
