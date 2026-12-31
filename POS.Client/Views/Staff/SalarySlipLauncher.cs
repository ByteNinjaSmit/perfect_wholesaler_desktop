using System.Windows;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Staff;

/// <summary>The one way a payslip is opened: the slip window, then the print window if asked there.</summary>
public sealed class SalarySlipLauncher : ISalarySlipLauncher
{
    private readonly IStaffService _staff;
    private readonly IBusinessService _business;

    public SalarySlipLauncher(IStaffService staff, IBusinessService business)
    {
        _staff = staff;
        _business = business;
    }

    public async Task ShowAsync(string salaryId)
    {
        var salary = await _staff.GetSalaryByIdAsync(salaryId)
                     ?? throw new InvalidOperationException("Salary record not found.");
        Open(salary, await _business.GetAsync(), staff: null);
    }

    public static void Open(StaffSalary salary, Business? business, SalaryBoardStaff? staff)
    {
        var window = new SalaryPayslipWindow(SalaryPayslip.From(salary, business, staff));
        ShowOwned(window);
        if (window.PrintRequested)
            ShowOwned(new SalarySlipPrintWindow(SalarySlipPrintData.From(salary, business)));
    }

    private static void ShowOwned(Window window)
    {
        window.Owner = Application.Current.MainWindow;
        window.ShowDialog();
    }
}
