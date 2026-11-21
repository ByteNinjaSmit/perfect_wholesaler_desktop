using System.Windows.Controls;
using POS.Client.ViewModels.Reports;

namespace POS.Client.Views.Reports;

public partial class AuditLogView : UserControl
{
    public AuditLogView(AuditLogViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        Loaded += async (_, _) => await vm.InitAsync();
    }
}
