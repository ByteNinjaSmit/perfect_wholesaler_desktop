using POS.Client.Constants;
using POS.Client.Services.Export;

namespace POS.Client.Models;

/// <summary>One amount line of the on-screen payslip.</summary>
public sealed record PayslipLine(string Label, decimal Amount)
{
    public string AmountText => ExportFormatting.FormatInr(Amount);
}

/// <summary>
/// The on-screen payslip preview of a generated salary. Header and employee details come from
/// <see cref="SalarySlipPrintData"/> (the printed slip), so both always agree.
/// </summary>
public sealed class SalaryPayslip
{
    private const decimal RateTolerance = 0.01m;
    private const string MonthlyBasis = "monthly";

    public required SalarySlipPrintData Slip { get; init; }
    public string SlipRef { get; init; } = string.Empty;
    public string Designation { get; init; } = string.Empty;
    public string StaffCode { get; init; } = string.Empty;
    public string BankText => Slip.HasBank ? Slip.StaffBank : "—";
    public string DaysText { get; init; } = string.Empty;
    public string EarnedNote { get; init; } = string.Empty;
    public IReadOnlyList<PayslipLine> Earnings { get; init; } = Array.Empty<PayslipLine>();
    public IReadOnlyList<PayslipLine> Deductions { get; init; } = Array.Empty<PayslipLine>();

    /// <summary>Information only: already handed over, so not in any total here.</summary>
    public IReadOnlyList<string> SeparateBonuses { get; init; } = Array.Empty<string>();
    public bool HasSeparateBonuses => SeparateBonuses.Count > 0;
    public string SeparateBonusTitle => $"{StaffBonusConstants.PaidSeparately} (not part of net pay)";

    public string TotalEarningsText => ExportFormatting.FormatInr(Earnings.Sum(l => l.Amount));
    public string TotalDeductionsText => ExportFormatting.FormatInr(Deductions.Sum(l => l.Amount));
    public string NetText => ExportFormatting.FormatInr(Slip.NetPayable);
    public string PaidText =>
        $"Paid {ExportFormatting.FormatInr(Slip.AmountPaid)}  •  Due {ExportFormatting.FormatInr(Slip.BalanceDue)}";

    /// <param name="staff">Board staff with the current pay terms; null when opened from history.</param>
    public static SalaryPayslip From(StaffSalary salary, Business? business, SalaryBoardStaff? staff)
    {
        var slip = SalarySlipPrintData.From(salary, business);
        var earnings = new List<PayslipLine>();
        var deductions = new List<PayslipLine>();
        var earnedNote = salary.PerDayRate > 0
            ? $"Earned {ExportFormatting.FormatInr(salary.Basic)} = {slip.PayableDays} days × {ExportFormatting.FormatInr(salary.PerDayRate)}"
            : string.Empty;

        // Base minus loss of pay is only shown when the current monthly terms still match the record
        // (a raise since then, a final cycle or a daily wage show what was earned).
        if (staff != null && !salary.IsFinal && salary.PerDayRate > 0
            && (salary.PayBasis ?? MonthlyBasis) == MonthlyBasis
            && Math.Abs(staff.SalaryAmount / SalaryCycle.DefaultDays - salary.PerDayRate) < RateTolerance
            && staff.SalaryAmount >= salary.Basic)
        {
            earnings.Add(new PayslipLine("Base salary", staff.SalaryAmount));
            if (staff.SalaryAmount > salary.Basic)
                deductions.Add(new PayslipLine("Loss of pay", staff.SalaryAmount - salary.Basic));
        }
        else earnings.Add(new PayslipLine("Earned salary", salary.Basic));

        earnings.Add(new PayslipLine("Bonus", salary.Bonus));
        earnings.Add(new PayslipLine("Incentive", salary.Incentive));
        earnings.Add(new PayslipLine("Overtime", salary.Overtime));
        deductions.Add(new PayslipLine("Advance recovery", salary.DeductionAdvance));
        deductions.Add(new PayslipLine("Penalty", salary.DeductionPenalty));
        deductions.Add(new PayslipLine("Other", salary.DeductionOther));
        if (salary.DeductionLeave > 0) deductions.Add(new PayslipLine("Absent (old method)", salary.DeductionLeave));

        var role = salary.StaffRef?.Role;
        if (string.IsNullOrWhiteSpace(role)) role = staff?.Role;

        return new SalaryPayslip
        {
            Slip = slip,
            SlipRef = salary.Id.Length > 8 ? salary.Id[^8..].ToUpperInvariant() : salary.Id.ToUpperInvariant(),
            Designation = string.IsNullOrWhiteSpace(role) ? "—" : StaffEnums.RoleLabel(role),
            StaffCode = string.IsNullOrWhiteSpace(salary.StaffRef?.StaffCode) ? "—" : salary.StaffRef!.StaffCode,
            DaysText = $"{slip.DaysPresent} present  •  {slip.DaysAbsent} absent  •  {slip.PayableDays} payable",
            EarnedNote = earnedNote,
            Earnings = earnings,
            Deductions = deductions,
            SeparateBonuses = salary.SeparateBonuses?.Select(b => b.SlipText).ToList() ?? new List<string>(),
        };
    }
}
