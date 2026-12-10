using System.Windows;
using POS.Client.Models;

namespace POS.Client.Views.Staff;

/// <summary>On-screen payslip. Printing is handed to the salary-slip print window by the caller.</summary>
public partial class SalaryPayslipWindow : Window
{
    public bool PrintRequested { get; private set; }

    public SalaryPayslipWindow(SalaryPayslip payslip)
    {
        InitializeComponent();
        DataContext = payslip;
    }

    private void Print_Click(object sender, RoutedEventArgs e)
    {
        PrintRequested = true;
        Close();
    }
}
