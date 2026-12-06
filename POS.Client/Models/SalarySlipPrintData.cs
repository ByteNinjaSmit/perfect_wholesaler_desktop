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
    public int TotalDaysMarked { get; set; }
    public int DaysWorked { get; set; }
    public int DaysHalf { get; set; }
    public int DaysLeave { get; set; }
    public int DaysAbsent { get; set; }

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
        var totalDed = s.DeductionAdvance + s.DeductionPenalty + s.DeductionLeave + s.DeductionOther;

        return new SalarySlipPrintData
        {
            FirmName = string.IsNullOrWhiteSpace(biz?.Name) ? "BUSINESS" : biz!.Name,
            FirmAddress = firmAddress,
            FirmContact = string.Join("  ·  ", contactParts),

            PeriodLabel = s.PeriodLabel,
            PeriodRange = $"{FormatDate(s.PeriodStart)} — {FormatDate(s.PeriodEnd)}",
            StoreName = s.StoreRef?.Name ?? string.Empty,
            StatusLabel = s.StatusLabel,

            StaffName = name,
            StaffMeta = meta,
            StaffMobile = staff?.Mobile ?? string.Empty,
            StaffPan = staff?.PanNumber ?? string.Empty,
            StaffBank = string.Join(" · ", bankParts),
            StaffUpi = staff?.UpiVpa ?? string.Empty,

            TotalDaysMarked = s.DaysWorked + s.DaysAbsent + s.DaysLeave + s.DaysHalf,
            DaysWorked = s.DaysWorked,
            DaysHalf = s.DaysHalf,
            DaysLeave = s.DaysLeave,
            DaysAbsent = s.DaysAbsent,

            Earnings = new()
            {
                new SlipLine("Basic", s.Basic),
                new SlipLine("Bonus", s.Bonus),
                new SlipLine("Overtime", s.Overtime),
                new SlipLine("Incentive", s.Incentive),
            },
            Deductions = new()
            {
                new SlipLine("Advance Recovery", s.DeductionAdvance),
                new SlipLine("Penalty", s.DeductionPenalty),
                new SlipLine("Leave", s.DeductionLeave),
                new SlipLine("Other", s.DeductionOther),
            },
            GrossEarnings = gross,
            TotalDeductions = totalDed,
            NetPayable = s.NetPayable,

            AmountPaid = s.AmountPaid,
            BalanceDue = s.AmountDue,
            PaymentMode = string.IsNullOrWhiteSpace(s.PaymentMode) ? string.Empty : StaffEnums.PayModeLabel(s.PaymentMode),
            PaidOn = FormatDate(s.PaidAt),

            Notes = s.Notes,
        };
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
