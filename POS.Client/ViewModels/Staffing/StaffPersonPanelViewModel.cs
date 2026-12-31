using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Staffing;

/// <summary>
/// Side panel of the Staff tab: the selected person's summary, month calendar, money history and
/// profile. Actions are the row's own list; the tab carries them out.
/// </summary>
public partial class StaffPersonPanelViewModel : ObservableObject
{
    public const int SummarySection = 0;
    public const int AttendanceSection = 1;
    public const int MoneySection = 2;
    public const int ProfileSection = 3;

    private readonly IStaffService _staffService;
    private readonly StaffRights _rights;
    private string? _calendarStaffId;
    private bool _keepCalendar;
    private int _summaryVersion;

    public StaffMonthCalendarViewModel Calendar { get; }
    public StaffPersonMoneyViewModel Money { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasItem), nameof(ShowSalarySummary), nameof(StatusLine), nameof(ProfileLines))]
    private StaffListItem? _item;
    [ObservableProperty] private int _section = SummarySection;

    [ObservableProperty] private string _earnedSoFarText = string.Empty;
    [ObservableProperty] private string _takeHomeText = string.Empty;
    [ObservableProperty] private IReadOnlyList<PayLine> _workings = Array.Empty<PayLine>();
    [ObservableProperty] private string _cycleText = string.Empty;
    [ObservableProperty] private string _summaryNote = string.Empty;

    public bool HasItem => Item != null;
    public bool ShowAttendanceSection => _rights.ViewAttendance;
    public bool ShowMoneySection => _rights.ViewMoney;
    public bool ShowSalarySummary => _rights.ViewSalary && Item is { IsLeft: false };
    public bool ShowMoneyFigures => _rights.ViewSalary;

    public string StatusLine => Item == null ? string.Empty
        : Item.IsLeft ? Item.Staff.LeftLabel : "Active";

    /// <summary>A day was corrected in the calendar: rows and totals must be read again.</summary>
    public event Func<Task>? AttendanceChanged;

    public StaffPersonPanelViewModel(IStaffService staffService, IPermissionService permissions,
        StaffMonthCalendarViewModel calendar, StaffPersonMoneyViewModel money)
    {
        _staffService = staffService;
        _rights = new StaffRights(permissions);
        Calendar = calendar;
        Money = money;
        Calendar.Changed += OnCalendarChanged;
    }

    private async void OnCalendarChanged()
    {
        // The calendar already shows the corrected day; reloading it would jump back to this month.
        _keepCalendar = true;
        try
        {
            if (AttendanceChanged != null) await AttendanceChanged();
        }
        finally { _keepCalendar = false; }
    }

    /// <summary>Shows one person; the same object again changes nothing.</summary>
    public async Task ShowAsync(StaffListItem? item)
    {
        if (ReferenceEquals(item, Item)) return;
        var samePerson = item != null && item.Id == Item?.Id;
        Item = item;
        if (!samePerson) ClearSummary();
        if (item == null) return;
        if (!(_keepCalendar && samePerson)) _calendarStaffId = null;
        await Task.WhenAll(LoadSummaryAsync(item), LoadSectionAsync());
    }

    partial void OnSectionChanged(int value) => _ = LoadSectionAsync();

    // The calendar and the money list are read only when they are looked at.
    private async Task LoadSectionAsync()
    {
        if (Item is not { } item) return;
        if (Section == AttendanceSection && ShowAttendanceSection)
        {
            if (_calendarStaffId == item.Id || (_keepCalendar && _calendarStaffId != null)) return;
            _calendarStaffId = item.Id;
            await Calendar.ShowAsync(item.Staff);
        }
        else if (Section == MoneySection && ShowMoneySection)
        {
            await Money.ShowAsync(item.Id);
        }
    }

    private void ClearSummary()
    {
        EarnedSoFarText = TakeHomeText = CycleText = SummaryNote = string.Empty;
        Workings = Array.Empty<PayLine>();
    }

    private async Task LoadSummaryAsync(StaffListItem item)
    {
        var version = ++_summaryVersion;
        if (!ShowSalarySummary) return;
        var cycle = item.Row.Cycle;
        EarnedSoFarText = cycle?.Earned is { } earned ? ExportFormatting.FormatInr(earned) : "—";
        try
        {
            // The running cycle, so "earned so far" and the workings talk about the same days.
            var result = await _staffService.PreviewSalaryAsync(
                new GenerateSalaryRequest { StaffId = item.Id, PeriodStart = cycle?.PeriodStart });
            if (version != _summaryVersion) return;
            if (result.Success && result.Data != null) Apply(result.Data);
            else Fail(result.Message);
        }
        catch (Exception ex)
        {
            if (version == _summaryVersion) Fail(ex.Message);
        }
    }

    private void Apply(SalaryPreview preview)
    {
        SummaryNote = string.Join(Environment.NewLine, preview.Warnings);
        CycleText = preview.Cycle == null ? string.Empty
            : $"{preview.Cycle.RangeLabel} · salary on {StaffDates.Long(preview.Cycle.DueDate)}";
        Workings = PayLines.From(preview);
        TakeHomeText = ExportFormatting.FormatInr(preview.NetPayable);
    }

    private void Fail(string message)
    {
        Workings = Array.Empty<PayLine>();
        TakeHomeText = "—";
        CycleText = string.Empty;
        SummaryNote = message.Length > 0 ? message : "Could not load the salary summary.";
    }

    public IReadOnlyList<PayLine> ProfileLines => Item?.Staff is { } s
        ? new[]
        {
            new PayLine("Mobile", Text(s.Mobile)),
            new PayLine("Email", Text(s.Email)),
            new PayLine("Store", s.StoreRef?.Name ?? "Central"),
            new PayLine("Salary", s.PayLabel),
            new PayLine("Joined", StaffDates.Long(s.JoiningDate?.Length >= 10 ? s.JoiningDate[..10] : null)),
            new PayLine("Shift", $"{s.ShiftMinutes / 60m:0.##} hours"),
            new PayLine("Overtime", s.OvertimeAllowed ? $"{ExportFormatting.FormatInr(s.OvertimeRate)} an hour" : "Not allowed"),
            new PayLine("Incentive", s.IncentiveEligible ? "Eligible" : "Not eligible"),
            new PayLine("Bank", Text(string.Join(" · ", new[] { s.BankName, s.BankAccount, s.Ifsc }.Where(v => !string.IsNullOrWhiteSpace(v))))),
            new PayLine("UPI", Text(s.UpiVpa)),
            new PayLine("PAN", Text(s.PanNumber)),
            new PayLine("Address", Text(s.Address)),
            new PayLine("Emergency", Text(s.EmergencyContact)),
            new PayLine("Notes", Text(s.Notes)),
        }
        : Array.Empty<PayLine>();

    private static string Text(string? value) => string.IsNullOrWhiteSpace(value) ? "—" : value;
}
