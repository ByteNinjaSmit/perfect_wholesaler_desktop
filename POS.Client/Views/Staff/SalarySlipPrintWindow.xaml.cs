using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.Helpers;
using POS.Client.Models;

namespace POS.Client.Views.Staff;

public partial class SalarySlipPrintWindow : Window
{
    private readonly SalarySlipPrintData _data;

    public SalarySlipPrintWindow(SalarySlipPrintData data, bool autoPrint = false)
    {
        InitializeComponent();
        _data = data;
        DataContext = data;
        if (autoPrint) Loaded += (_, _) => DoPrint();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.F2) { DoPrint(); e.Handled = true; }
        else if (e.Key == Key.Escape) { Close(); e.Handled = true; }
        base.OnPreviewKeyDown(e);
    }

    private void Print_Click(object sender, RoutedEventArgs e) => DoPrint();
    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private PrintJob BuildJob() => new()
    {
        Title    = $"Salary Slip - {_data.StaffName} - {_data.PeriodLabel}",
        FileStem = $"SalarySlip-{_data.StaffName}-{_data.PeriodLabel}",
        Paper    = PrintPaper.A4,
        Root     = PrintRoot,
    };

    private void DoPrint()
    {
        if (PrintOutput.Print(BuildJob()).Done) Close();
    }

    private void SavePdf_Click(object sender, RoutedEventArgs e) => PrintOutput.SavePdf(BuildJob());
}
