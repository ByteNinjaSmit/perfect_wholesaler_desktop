using System.Windows.Controls;
using POS.Client.ViewModels;

namespace POS.Client.Views.Settings;

public partial class PrinterSettingsView : UserControl
{
    public PrinterSettingsView(PrinterSettingsViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        // Printers can be plugged in between visits: re-scan every time the screen opens.
        Loaded += (_, _) => viewModel.Load();
    }
}
