using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Models;

namespace POS.Client.ViewModels.Staffing;

/// <summary>What the signed-in user may do with the day on screen.</summary>
public readonly record struct AttendanceDayRights(bool CanMark, bool CanUndo, bool CanCheckOut, bool IsToday);

/// <summary>One person on the Day view. Kept while the board reloads, so the list does not jump.</summary>
public sealed class StaffAttendanceLine : ObservableObject
{
    private AttendanceDayRights _rights;

    public StaffAttendanceLine(AttendanceBoardRow row, AttendanceDayRights rights)
    {
        Row = row;
        _rights = rights;
    }

    public AttendanceBoardRow Row { get; private set; }
    public string StaffId => Row.Staff.Id;
    public string Name => Row.Staff.Name;
    public string Subtitle => Row.Staff.Subtitle;

    public bool IsPresent => Row.IsInList;
    public bool IsAbsent => Row.IsAbsent;
    public bool IsNotMarked => !IsPresent && !IsAbsent;
    public bool IsIdle => Row.IsIdle;
    public string StatusText => IsPresent ? "Present" : IsAbsent ? "Absent" : "Not marked";

    public bool ShowSwitch => _rights.CanMark;
    public bool ShowStatusText => !ShowSwitch;
    /// <summary>Undoing a check-in of today needs more than marking does.</summary>
    public bool CanChooseAbsent => !_rights.IsToday || !IsPresent || _rights.CanUndo;
    public bool ShowCheckOut => _rights.IsToday && _rights.CanCheckOut && Row.CanCheckOut;

    public string InLabel => IsPresent ? Row.InLabel : "—";
    public string OutLabel => IsPresent ? Row.OutLabel : "—";

    public void Update(AttendanceBoardRow row, AttendanceDayRights rights)
    {
        Row = row;
        _rights = rights;
        Refresh();
    }

    /// <summary>The row changed (saved, or a request started / ended).</summary>
    public void Refresh() => OnPropertyChanged(string.Empty);
}
