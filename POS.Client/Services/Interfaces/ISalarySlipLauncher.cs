namespace POS.Client.Services.Interfaces;

/// <summary>Opens the payslip of a generated salary, with printing from there. Throws when it cannot be loaded.</summary>
public interface ISalarySlipLauncher
{
    Task ShowAsync(string salaryId);
}
