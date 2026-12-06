using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

/// <summary>
/// Read-only 360° view of one staff member: profile, what they have earned so far this month from
/// attendance (monthly and daily pay both converted to today), their credit (advances), and every
/// tracked record - attendance, salaries, advances, settlements and incentives.
/// </summary>
public partial class StaffViewViewModel : BaseViewModel
{
    private const int HistoryPageSize = 100;
    private const string DateFormat = "yyyy-MM-dd";

    private readonly IStaffService _staffService;
    private readonly ICashAdvanceService _advances;
    private readonly IStaffSettlementService _settlements;
    private readonly IStaffIncentiveService _incentives;

    [ObservableProperty] private Staff _staff = new();

    // ── Earned to date (attendance based dry run for the current month) ──
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPreview), nameof(EarnedToDate), nameof(NetToday))]
    private SalaryPreview? _preview;
    [ObservableProperty] private string _previewError = string.Empty;
    public bool HasPreview => Preview != null;

    /// <summary>Gross earned so far this month: pay for days present, minus absences, plus overtime/incentive/bonus.</summary>
    public decimal EarnedToDate => Preview?.Gross ?? 0m;

    /// <summary>What is payable today after recovering the staff's credit.</summary>
    public decimal NetToday => Preview?.NetPayable ?? 0m;

    // ── Money summary ───────────────────────────────────────────────────
    [ObservableProperty] private decimal _creditOwed;
    [ObservableProperty] private decimal _unpaidSalary;
    [ObservableProperty] private decimal _totalPaid;

    // ── Tracks ──────────────────────────────────────────────────────────
    public ObservableCollection<StaffAttendance> Attendance { get; } = new();
    public ObservableCollection<StaffSalary> Salaries { get; } = new();
    public ObservableCollection<CashAdvance> Advances { get; } = new();
    public ObservableCollection<StaffSettlementRecord> Settlements { get; } = new();
    public ObservableCollection<StaffIncentive> Incentives { get; } = new();

    // ── Profile display ─────────────────────────────────────────────────
    public string Title => $"{Staff.Name}  ·  {Staff.StaffCode}";
    public string JoiningDisplay => FormatIso(Staff.JoiningDate);
    public string ShiftDisplay => $"{Staff.ShiftMinutes / 60m:0.##} hours";
    public string PayDisplay => Staff.PayLabel;
    public string OvertimeDisplay => Staff.OvertimeAllowed ? $"Allowed (₹{Staff.OvertimeRate:N0}/hr)" : "Not allowed";
    public string IncentiveDisplay => Staff.IncentiveEligible ? "Eligible" : "Not eligible";
    public string MonthLabel => POS.Client.Helpers.IstDateTime.Today.ToString("MMMM yyyy", CultureInfo.InvariantCulture);

    public StaffViewViewModel(
        IStaffService staffService, ICashAdvanceService advances,
        IStaffSettlementService settlements, IStaffIncentiveService incentives)
    {
        _staffService = staffService;
        _advances = advances;
        _settlements = settlements;
        _incentives = incentives;
    }

    public async Task LoadAsync(Staff staff)
    {
        Staff = staff;
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(JoiningDisplay));
        OnPropertyChanged(nameof(ShiftDisplay));
        OnPropertyChanged(nameof(PayDisplay));
        OnPropertyChanged(nameof(OvertimeDisplay));
        OnPropertyChanged(nameof(IncentiveDisplay));

        SetBusy(true, "Loading staff details…");
        // Independent sections: one failing must not blank the others.
        await Task.WhenAll(LoadPreviewAsync(), LoadAttendanceAsync(), LoadSalariesAsync(),
            LoadAdvancesAsync(), LoadSettlementsAsync(), LoadIncentivesAsync());
        SetBusy(false, string.Empty);
    }

    private async Task LoadPreviewAsync()
    {
        try
        {
            var today = POS.Client.Helpers.IstDateTime.Today;
            var start = new DateTime(today.Year, today.Month, 1);
            var result = await _staffService.PreviewSalaryAsync(new GenerateSalaryRequest
            {
                StaffId = Staff.Id,
                PeriodStart = start.ToString(DateFormat),
                PeriodEnd = start.AddMonths(1).AddDays(-1).ToString(DateFormat),
            });
            if (result.Success && result.Data != null) Preview = result.Data;
            else PreviewError = result.Message;
        }
        catch (Exception ex) { PreviewError = ex.Message; }
    }

    private async Task LoadAttendanceAsync()
    {
        try
        {
            var today = POS.Client.Helpers.IstDateTime.Today;
            var page = await _staffService.GetAttendanceAsync(1, HistoryPageSize, Staff.Id, null,
                new DateTime(today.Year, today.Month, 1).ToString(DateFormat), today.ToString(DateFormat));
            Fill(Attendance, page.Items);
        }
        catch { /* section stays empty */ }
    }

    private async Task LoadSalariesAsync()
    {
        try
        {
            var page = await _staffService.GetSalariesAsync(1, HistoryPageSize, Staff.Id);
            Fill(Salaries, page.Items);
            UnpaidSalary = page.Items.Where(s => s.IsPayable).Sum(s => s.AmountDue);
            TotalPaid = page.Items.Sum(s => s.AmountPaid);
        }
        catch { /* section stays empty */ }
    }

    private async Task LoadAdvancesAsync()
    {
        try
        {
            var page = await _advances.GetPagedAsync(1, HistoryPageSize, null, "staff", Staff.Id);
            Fill(Advances, page.Items);
            CreditOwed = page.Items.Where(a => a.CanRepay).Sum(a => a.AmountPending);
        }
        catch { /* section stays empty */ }
    }

    private async Task LoadSettlementsAsync()
    {
        try { Fill(Settlements, await _settlements.GetSettlementsAsync(Staff.Id)); }
        catch { /* section stays empty */ }
    }

    private async Task LoadIncentivesAsync()
    {
        try
        {
            var page = await _incentives.GetPagedAsync(1, HistoryPageSize, Staff.Id);
            Fill(Incentives, page.Items);
        }
        catch { /* section stays empty */ }
    }

    private static void Fill<T>(ObservableCollection<T> target, IEnumerable<T> source)
    {
        target.Clear();
        foreach (var item in source) target.Add(item);
    }

    private static string FormatIso(string? iso) =>
        DateTime.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var d)
            ? d.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture) : "—";
}
