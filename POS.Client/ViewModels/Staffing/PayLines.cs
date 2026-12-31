using POS.Client.Models;
using POS.Client.Services.Export;

namespace POS.Client.ViewModels.Staffing;

/// <summary>One line of "how the salary is worked out".</summary>
public sealed record PayLine(string Label, string Value, bool IsTotal = false);

/// <summary>The same calculation lines from a dry run (not generated yet) or from a generated salary.</summary>
public static class PayLines
{
    public static IReadOnlyList<PayLine> From(SalaryPreview p)
    {
        var days = p.Cycle?.CycleDays ?? SalaryCycle.DefaultDays;
        return Build($"{p.Days.PayableDays} of {days}", p.PerDayRate, p.Basic, p.Overtime, p.Incentive, p.Bonus,
            p.Penalty, p.DeductionOther, p.Advance.Deducted, p.NetPayable, paid: 0);
    }

    public static IReadOnlyList<PayLine> From(StaffSalary s)
    {
        var days = s.PayableDays > 0 ? s.PayableDays : s.PresentDaysDisplay;
        return Build($"{days}", s.PerDayRate, s.Basic, s.Overtime, s.Incentive, s.Bonus,
            s.DeductionPenalty, s.DeductionOther + s.DeductionLeave, s.DeductionAdvance, s.NetPayable, s.AmountPaid);
    }

    private static IReadOnlyList<PayLine> Build(string days, decimal rate, decimal basic, decimal overtime,
        decimal incentive, decimal bonus, decimal penalty, decimal other, decimal advance, decimal net, decimal paid)
    {
        var lines = new List<PayLine>
        {
            new("Paid days", days),
            new(rate > 0 ? $"Earned ({Inr(rate)} a day)" : "Earned", Inr(basic)),
        };
        void Add(string label, decimal amount, string sign)
        {
            if (amount != 0) lines.Add(new PayLine(label, sign + Inr(amount)));
        }
        Add("Overtime", overtime, "+ ");
        Add("Incentive", incentive, "+ ");
        Add("Bonus", bonus, "+ ");
        Add("Penalty", penalty, "− ");
        Add("Other deduction", other, "− ");
        Add("Advance cut", advance, "− ");
        lines.Add(new PayLine("Net salary", Inr(net), IsTotal: true));
        if (paid > 0)
        {
            lines.Add(new PayLine("Already paid", "− " + Inr(paid)));
            lines.Add(new PayLine("Left to pay", Inr(Math.Max(0, net - paid)), IsTotal: true));
        }
        return lines;
    }

    private static string Inr(decimal amount) => ExportFormatting.FormatInr(amount);
}
