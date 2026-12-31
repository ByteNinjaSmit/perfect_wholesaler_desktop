using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Staffing;

/// <summary>Add or edit one staff member (the Staff window).</summary>
public partial class StaffFormViewModel : BaseViewModel
{
    private const decimal DefaultShiftHours = 8;
    private const decimal MinShiftHours = 1;
    private const decimal MaxShiftHours = 24;
    private const string DefaultRole = "salesman";

    private readonly IStaffService _staffService;
    private readonly IStoreService _storeService;
    private readonly IPermissionService _permissions;
    private readonly IAuthService _authService;
    private readonly Staff? _staff;

    [ObservableProperty] private string _name = string.Empty;
    [ObservableProperty] private string _staffCode = string.Empty;
    [ObservableProperty] private string _mobile = string.Empty;
    [ObservableProperty] private string _email = string.Empty;
    [ObservableProperty] private StaffEnums.Option? _selectedRole;
    [ObservableProperty] private Store? _selectedStore;
    [ObservableProperty] private StaffEnums.Option? _selectedFrequency;
    [ObservableProperty] private decimal _salaryAmount;
    [ObservableProperty] private decimal _dailyRate;
    [ObservableProperty] private bool _overtimeAllowed;
    [ObservableProperty] private decimal _overtimeRate;
    [ObservableProperty] private bool _incentiveEligible = true;
    /// <summary>Standard shift in hours; time worked beyond it counts as overtime.</summary>
    [ObservableProperty] private decimal _shiftHours = DefaultShiftHours;
    /// <summary>Create only: advance the staff already owes (recorded as an opening advance).</summary>
    [ObservableProperty] private decimal _openingAdvance;
    [ObservableProperty] private DateTime? _joiningDate = IstDateTime.Today;
    [ObservableProperty] private string _bankName = string.Empty;
    [ObservableProperty] private string _bankAccount = string.Empty;
    [ObservableProperty] private string _ifsc = string.Empty;
    [ObservableProperty] private string _upiVpa = string.Empty;
    [ObservableProperty] private string _panNumber = string.Empty;
    [ObservableProperty] private string _address = string.Empty;
    [ObservableProperty] private string _emergencyContact = string.Empty;
    [ObservableProperty] private string _notes = string.Empty;

    public ObservableCollection<Store> Stores { get; } = new();
    public IReadOnlyList<StaffEnums.Option> RoleOptions => StaffEnums.RoleOptions;
    public IReadOnlyList<StaffEnums.Option> FrequencyOptions => StaffEnums.SalaryFrequencyOptions;

    public bool IsEditing => _staff != null;
    public string Heading => _staff == null ? "Add Staff" : $"Edit {_staff.Name}";
    /// <summary>The opening advance is a cash-advance record: new staff only, with that module's create right.</summary>
    public bool CanSetOpeningAdvance => !IsEditing && _permissions.CanCreate(AppModules.CashAdvances);
    public bool CanSave => IsEditing ? _permissions.CanUpdate(AppModules.Staff) : _permissions.CanCreate(AppModules.Staff);

    public bool Saved { get; private set; }

    /// <summary>The window closes.</summary>
    public event Action? Completed;

    public StaffFormViewModel(IStaffService staffService, IStoreService storeService,
        IPermissionService permissions, IAuthService authService, Staff? staff)
    {
        _staffService = staffService;
        _storeService = storeService;
        _permissions = permissions;
        _authService = authService;
        _staff = staff;
        _selectedRole = RoleOptions.FirstOrDefault(o => o.Value == DefaultRole);
        _selectedFrequency = FrequencyOptions.FirstOrDefault();
        if (staff != null) Fill(staff);
    }

    private void Fill(Staff staff)
    {
        Name = staff.Name;
        StaffCode = staff.StaffCode;
        Mobile = staff.Mobile;
        Email = staff.Email;
        SelectedRole = RoleOptions.FirstOrDefault(o => o.Value == staff.Role) ?? RoleOptions.First();
        SelectedFrequency = FrequencyOptions.FirstOrDefault(o => o.Value == staff.SalaryFrequency) ?? FrequencyOptions.First();
        SalaryAmount = staff.SalaryAmount;
        DailyRate = staff.DailyRate;
        OvertimeAllowed = staff.OvertimeAllowed;
        OvertimeRate = staff.OvertimeRate;
        IncentiveEligible = staff.IncentiveEligible;
        ShiftHours = staff.ShiftMinutes > 0 ? Math.Round(staff.ShiftMinutes / 60m, 2) : DefaultShiftHours;
        JoiningDate = DateTime.TryParse(staff.JoiningDate, out var joined) ? joined : null;
        BankName = staff.BankName;
        BankAccount = staff.BankAccount;
        Ifsc = staff.Ifsc;
        UpiVpa = staff.UpiVpa;
        PanNumber = staff.PanNumber;
        Address = staff.Address;
        EmergencyContact = staff.EmergencyContact;
        Notes = staff.Notes;
    }

    [RelayCommand]
    public async Task InitAsync()
    {
        try
        {
            var stores = await _storeService.GetAllAsync();
            Stores.Clear();
            // A store user adds / edits staff of their own store only; head office also has Central.
            var ownStoreId = _authService.CurrentUser?.StoreId;
            if (string.IsNullOrEmpty(ownStoreId))
            {
                Stores.Add(new Store { Id = StaffHub.AllStores, Name = "— Central (no store) —" });
                foreach (var s in stores) Stores.Add(s);
            }
            else
            {
                foreach (var s in stores.Where(x => x.Id == ownStoreId)) Stores.Add(s);
            }
            var current = _staff?.StoreRef is { HasValue: true } own ? own.Id : null;
            SelectedStore = Stores.FirstOrDefault(s => s.Id == (current ?? StaffHub.AllStores)) ?? Stores.FirstOrDefault();
        }
        catch (Exception ex) { SetError(ex.Message); }
    }

    /// <summary>Null when the form can be saved.</summary>
    public string? Validate()
    {
        if (string.IsNullOrWhiteSpace(Name)) return "Staff name is required.";
        if (!Name.Any(char.IsLetter)) return "Staff name must contain letters (it cannot be only digits or symbols).";
        if (SelectedRole == null) return "Please select a role.";
        if (!IndianFormats.IsValidMobile(Mobile)) return IndianFormats.MobileMessage;
        if (!IndianFormats.IsValidPan(PanNumber)) return IndianFormats.PanMessage;
        if (SalaryAmount < 0 || DailyRate < 0 || OvertimeRate < 0 || OpeningAdvance < 0)
            return "Salary, daily rate, overtime rate and opening advance cannot be negative.";
        if (ShiftHours < MinShiftHours || ShiftHours > MaxShiftHours) return "Shift must be between 1 and 24 hours.";
        if (!string.IsNullOrWhiteSpace(Email) && !Email.Contains('@')) return "Enter a valid email or leave it blank.";
        return null;
    }

    // Status is not part of a save: staff leave / return only through Deactivate / Reactivate.
    public StaffSaveRequest BuildRequest() => new()
    {
        Name = Name.Trim(),
        Role = SelectedRole!.Value,
        StaffCode = NullIfBlank(StaffCode),
        Mobile = NullIfBlank(IndianFormats.NormalizeMobile(Mobile)),
        Email = NullIfBlank(Email),
        StoreId = NullIfBlank(SelectedStore?.Id),
        SalaryFrequency = SelectedFrequency?.Value ?? FrequencyOptions.First().Value,
        SalaryAmount = SalaryAmount,
        DailyRate = DailyRate,
        OvertimeAllowed = OvertimeAllowed,
        OvertimeRate = OvertimeRate,
        IncentiveEligible = IncentiveEligible,
        ShiftMinutes = (int)Math.Round(ShiftHours * 60),
        OpeningAdvance = CanSetOpeningAdvance && OpeningAdvance > 0 ? OpeningAdvance : null,
        JoiningDate = JoiningDate?.ToString("yyyy-MM-dd"),
        BankName = NullIfBlank(BankName),
        BankAccount = NullIfBlank(BankAccount),
        Ifsc = NullIfBlank(Ifsc),
        UpiVpa = NullIfBlank(UpiVpa),
        PanNumber = NullIfBlank(PanNumber),
        Address = NullIfBlank(Address),
        EmergencyContact = NullIfBlank(EmergencyContact),
        Notes = NullIfBlank(Notes),
    };

    [RelayCommand]
    private Task SaveAsync() => RunExclusiveAsync(async () =>
    {
        ClearError();
        if (!CanSave) { SetError("You don't have permission to save staff."); return; }
        if (Validate() is { } problem) { SetError(problem); return; }

        SetBusy(true, "Saving…");
        try
        {
            var result = _staff != null
                ? await _staffService.UpdateAsync(_staff.Id, BuildRequest())
                : await _staffService.CreateAsync(BuildRequest());
            if (result.Success)
            {
                Saved = true;
                Completed?.Invoke();
            }
            else SetError(result.Message.Length > 0 ? result.Message : "Save failed.");
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false); }
    });

    private static string? NullIfBlank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
