using POS.Client.Constants;
using POS.Client.Helpers;

namespace POS.Client.Models;

/// <summary>
/// A4 salary-slip print payload. Built from a fully-populated <see cref="StaffSalary"/>
/// (single-salary read) plus the business profile for the header. Mirrors the web
/// PrintableSalarySlip layout.
/// </summary>
public class SalarySlipPrintData
{
    // ── Firm header ─────────────────────────────────────────────────
    public string FirmName { get; set; } = "BUSINESS";
    public string FirmAddress { get; set; } = string.Empty;
    public string FirmContact { get; set; } = string.Empty;

    // ── Title / period ──────────────────────────────────────────────
    public string PeriodLabel { get; set; } = string.Empty;
    public string PeriodRange { get; set; } = string.Empty;
    public string StoreName { get; set; } = string.Empty;
    public bool HasStore => !string.IsNullOrWhiteSpace(StoreName);
    public string StatusLabel { get; set; } = string.Empty;

    // ── Employee ────────────────────────────────────────────────────
    public string StaffName { get; set; } = "—";
    public string StaffMeta { get; set; } = string.Empty;     // Code · role
    public string StaffMobile { get; set; } = string.Empty;
    public bool HasMobile => !string.IsNullOrWhiteSpace(StaffMobile);
    public string StaffPan { get; set; } = string.Empty;
    public bool HasPan => !string.IsNullOrWhiteSpace(StaffPan);
    public string StaffBank { get; set; } = string.Empty;
    public bool HasBank => !string.IsNullOrWhiteSpace(StaffBank);
    public string StaffUpi { get; set; } = string.Empty;
    public bool HasUpi => !string.IsNullOrWhiteSpace(StaffUpi);

    // ── Attendance ──────────────────────────────────────────────────
    public int DaysPresent { get; set; }
    public int DaysAbsent { get; set; }
    public int PayableDays { get; set; }
    public decimal PerDayRate { get; set; }
    public bool HasPerDayRate => PerDayRate > 0;

    // ── Earnings / deductions ledgers ───────────────────────────────
    public List<SlipLine> Earnings { get; set; } = new();
    public List<SlipLine> Deductions { get; set; } = new();
    public decimal GrossEarnings { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal NetPayable { get; set; }

    // ── Payment status ──────────────────────────────────────────────
    public decimal AmountPaid { get; set; }
    public decimal BalanceDue { get; set; }
    public string PaymentMode { get; set; } = string.Empty;
    public bool HasPaymentMode => !string.IsNullOrWhiteSpace(PaymentMode);
    public string PaidOn { get; set; } = string.Empty;
    public bool HasPaidOn => !string.IsNullOrWhiteSpace(PaidOn);

    public string Notes { get; set; } = string.Empty;
    public bool HasNotes => !string.IsNullOrWhiteSpace(Notes);

    public string PrintedAt { get; set; } = $"Printed {POS.Client.Helpers.IstDateTime.Format(DateTime.Now, "dd-MMM-yyyy hh:mm tt")}";

    /// <summary>Compose the print payload from a salary + business profile.</summary>
    public static SalarySlipPrintData From(StaffSalary s, Business? biz)
    {
        var staff = s.StaffRef;
        var name = staff?.Name ?? "—";

        var meta = $"Code: {(string.IsNullOrWhiteSpace(staff?.StaffCode) ? "—" : staff!.StaffCode)}";
        if (!string.IsNullOrWhiteSpace(staff?.Role)) meta += $" · {StaffEnums.RoleLabel(staff!.Role)}";

        var bankParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(staff?.BankName)) bankParts.Add(staff!.BankName);
        if (!string.IsNullOrWhiteSpace(staff?.BankAccount)) bankParts.Add($"A/C {staff!.BankAccount}");
        if (!string.IsNullOrWhiteSpace(staff?.Ifsc)) bankParts.Add(staff!.Ifsc);

        var addr = biz?.Address;
        var firmAddress = !string.IsNullOrWhiteSpace(addr?.FullAddress)
            ? addr!.FullAddress
            : string.Join(", ", new[] { addr?.City, addr?.State, addr?.Pincode }
                .Where(x => !string.IsNullOrWhiteSpace(x)));

        var contactParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(biz?.Phone)) contactParts.Add($"Ph: {biz!.Phone}");
        if (!string.IsNullOrWhiteSpace(biz?.Email)) contactParts.Add(biz!.Email);
        if (!string.IsNullOrWhiteSpace(biz?.Gstin)) contactParts.Add($"GSTIN: {biz!.Gstin}");

        var gross = s.Basic + s.Bonus + s.Overtime + s.Incentive;
        // Salaries generated before the 30-day cycle carry no payable days / rate.
        var payableDays = s.PayableDays > 0 ? s.PayableDays : s.PresentDaysDisplay;
        var basicLabel = s.PerDayRate > 0 ? $"Basic ({payableDays} days × ₹{s.PerDayRate:N2})" : "Basic";
        var cycleTag = s.IsFinal ? "  ·  Final settlement" : s.PerDayRate > 0 ? "  (30-day cycle)" : string.Empty;

        var earnings = new List<SlipLine> { new(basicLabel, s.Basic), new("Bonus", s.Bonus) };
        if (s.Overtime > 0) earnings.Add(new SlipLine("Overtime", s.Overtime));
        earnings.Add(new SlipLine("Incentive", s.Incentive));

        var deductions = new List<SlipLine> { new("Advance Recovery", s.DeductionAdvance), new("Penalty", s.DeductionPenalty) };
        if (s.DeductionLeave > 0) deductions.Add(new SlipLine("Absent (old method)", s.DeductionLeave));
        deductions.Add(new SlipLine("Other", s.DeductionOther));
        var totalDed = s.DeductionAdvance + s.DeductionPenalty + s.DeductionLeave + s.DeductionOther;

        return new SalarySlipPrintData
        {
            FirmName = string.IsNullOrWhiteSpace(biz?.Name) ? "BUSINESS" : biz!.Name,
            FirmAddress = firmAddress,
            FirmContact = string.Join("  ·  ", contactParts),

            PeriodLabel = s.PeriodLabel,
            PeriodRange = $"{StaffDates.Long(s.PeriodStart)} — {StaffDates.Long(s.PeriodEnd)}{cycleTag}",
            StoreName = s.StoreRef?.Name ?? string.Empty,
            StatusLabel = s.StatusLabel,

            StaffName = name,
            StaffMeta = meta,
            StaffMobile = staff?.Mobile ?? string.Empty,
            StaffPan = staff?.PanNumber ?? string.Empty,
            StaffBank = string.Join(" · ", bankParts),
            StaffUpi = staff?.UpiVpa ?? string.Empty,

            DaysPresent = s.PresentDaysDisplay,
            DaysAbsent = s.AbsentDaysDisplay,
            PayableDays = payableDays,
            PerDayRate = s.PerDayRate,

            Earnings = earnings,
            Deductions = deductions,
            GrossEarnings = gross,
            TotalDeductions = totalDed,
            NetPayable = s.NetPayable,

            AmountPaid = s.AmountPaid,
            BalanceDue = s.AmountDue,
            PaymentMode = string.IsNullOrWhiteSpace(s.PaymentMode) ? string.Empty : StaffEnums.PayModeLabel(s.PaymentMode),
            PaidOn = FormatDate(s.PaidAt),

            Notes = NotesWithSeparateBonuses(s),
        };
    }

    // Shown on the slip for information: these were already handed over and are not in the net pay.
    private static string NotesWithSeparateBonuses(StaffSalary s)
    {
        if (s.SeparateBonuses is not { Count: > 0 } bonuses) return s.Notes;
        var lines = bonuses.Select(b => $"{StaffBonusConstants.PaidSeparately}: {b.SlipText}");
        return string.Join(Environment.NewLine, lines.Prepend(s.Notes).Where(l => !string.IsNullOrWhiteSpace(l)));
    }

    private static string FormatDate(string? iso) =>
        DateTime.TryParse(iso, out var d) ? d.ToLocalTime().ToString("dd-MMM-yyyy") : string.Empty;
}

/// <summary>One labelled amount row in an earnings/deductions ledger.</summary>
public class SlipLine
{
    public SlipLine(string label, decimal amount) { Label = label; Amount = amount; }
    public string Label { get; set; }
    public decimal Amount { get; set; }
}
