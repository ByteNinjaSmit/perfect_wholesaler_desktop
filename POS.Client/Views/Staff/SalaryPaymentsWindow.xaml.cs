using System.Windows;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Staff;

/// <summary>Read-only list of the payments recorded against one salary.</summary>
public partial class SalaryPaymentsWindow : Window
{
    public SalaryPaymentsWindow(IStaffService staffService, SalaryBoardRow row)
    {
        InitializeComponent();
        HeaderText.Text = $"Payments — {row.Staff.Name}  ({row.PeriodLabel})";
        Loaded += async (_, _) => await LoadAsync(staffService, row);
    }

    private async Task LoadAsync(IStaffService staffService, SalaryBoardRow row)
    {
        try
        {
            var salary = await staffService.GetSalaryByIdAsync(row.SalaryId!);
            if (salary == null) { StateText.Text = "Salary record not found."; return; }

            var payments = salary.Payments?.ToList() ?? new List<SalaryPaymentEntry>();
            PaymentsGrid.ItemsSource = payments;
            StateText.Text = payments.Count == 0 ? "No payment has been recorded yet." : string.Empty;
            TotalsText.Text = $"Net ₹{salary.NetPayable:N2}   ·   Paid ₹{salary.AmountPaid:N2}   ·   Due ₹{salary.AmountDue:N2}";
        }
        catch (Exception ex) { StateText.Text = $"Could not load payments: {ex.Message}"; }
    }
}
