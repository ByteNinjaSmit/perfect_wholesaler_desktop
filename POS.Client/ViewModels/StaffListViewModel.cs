using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;
using POS.Client.Views.Staff;

namespace POS.Client.ViewModels;

public partial class StaffListViewModel : BaseViewModel, IExportableList
{
    private readonly IStaffService _staffService;
    private readonly IStoreService _storeService;
    private readonly IPermissionService _permissions;
    private readonly IAuthService _authService;
    private readonly ITabularExportService _exporter;
    private readonly INavigationService _navigation;

    private const int PageSize = 30;

    // ── Form ────────────────────────────────────────────────────────
    [ObservableProperty] private string _editingId = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSetOpeningAdvance))]
    private bool _isEditing;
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
    [ObservableProperty] private decimal _shiftHours = 8;
    /// <summary>Create only: advance / credit the staff already owes (recorded as an opening advance).</summary>
    [ObservableProperty] private decimal _openingAdvance;
    [ObservableProperty] private DateTime? _joiningDate = POS.Client.Helpers.IstDateTime.Today;
    [ObservableProperty] private string _bankName = string.Empty;
    [ObservableProperty] private string _bankAccount = string.Empty;
    [ObservableProperty] private string _ifsc = string.Empty;
    [ObservableProperty] private string _upiVpa = string.Empty;
    [ObservableProperty] private string _panNumber = string.Empty;
    [ObservableProperty] private string _address = string.Empty;
    [ObservableProperty] private string _emergencyContact = string.Empty;
    [ObservableProperty] private string _notes = string.Empty;

    // ── List / search / pagination ──────────────────────────────────
    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private StaffEnums.Option? _filterRole;
    [ObservableProperty] private StaffEnums.Option? _filterStatus;
    [ObservableProperty] private int _currentPage = 1;
    [ObservableProperty] private int _totalPages = 1;
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private bool _hasNextPage;
    [ObservableProperty] private bool _hasPrevPage;

    public ObservableCollection<Staff> Staff { get; } = new();
    public ObservableCollection<Store> Stores { get; } = new();
    public IReadOnlyList<StaffEnums.Option> RoleOptions => StaffEnums.RoleOptions;
    public IReadOnlyList<StaffEnums.Option> FrequencyOptions => StaffEnums.SalaryFrequencyOptions;
    // Filter dropdowns prepend an "All" sentinel (null Value).
    public ObservableCollection<StaffEnums.Option> RoleFilters { get; } = new();
    public ObservableCollection<StaffEnums.Option> StatusFilters { get; } = new();

    public bool CanCreate => _permissions.CanCreate(AppModules.Staff);
    public bool CanUpdate => _permissions.CanUpdate(AppModules.Staff);
    /// <summary>The opening credit is a cash-advance record: new staff only, with that module's create right.</summary>
    public bool CanSetOpeningAdvance => !IsEditing && _permissions.CanCreate(AppModules.CashAdvances);

    public StaffListViewModel(IStaffService staffService, IStoreService storeService, IPermissionService permissions, IAuthService authService, ITabularExportService exporter, INavigationService navigation)
    {
        _navigation = navigation;
        _authService = authService;
        _staffService = staffService;
        _storeService = storeService;
        _permissions = permissions;
        _exporter = exporter;

        RoleFilters.Add(new StaffEnums.Option { Value = string.Empty, Label = "All Roles" });
        foreach (var r in StaffEnums.RoleOptions) RoleFilters.Add(r);
        StatusFilters.Add(new StaffEnums.Option { Value = string.Empty, Label = "All Status" });
        foreach (var s in StaffEnums.StatusOptions) StatusFilters.Add(s);

        _selectedRole = StaffEnums.RoleOptions.FirstOrDefault(o => o.Value == "salesman");
        _selectedFrequency = StaffEnums.SalaryFrequencyOptions.FirstOrDefault();
        _filterRole = RoleFilters.FirstOrDefault();
        _filterStatus = StatusFilters.FirstOrDefault();
    }

    // Staff another screen asked this one to open in the form (consumed by the next Init).
    private static (string Id, string Code)? _requestedEdit;

    /// <summary>Makes the next Staff List screen open <paramref name="staffId"/> in the form.</summary>
    public static void RequestEdit(string staffId, string staffCode) => _requestedEdit = (staffId, staffCode);

    [RelayCommand]
    public async Task InitAsync()
    {
        await LoadStoresAsync();
        await LoadStaffAsync();
        await OpenRequestedAsync();
    }

    private async Task OpenRequestedAsync()
    {
        if (_requestedEdit is not { } request) return;
        _requestedEdit = null;
        if (!CanUpdate) return;
        try
        {
            var staff = Staff.FirstOrDefault(s => s.Id == request.Id)
                // Not on the first page: look it up by its code.
                ?? (await _staffService.GetPagedAsync(1, PageSize, search: NullIfBlank(request.Code)))
                    .Items.FirstOrDefault(s => s.Id == request.Id);
            if (staff != null) EditStaff(staff);
            else SetError("That staff member could not be found.");
        }
        catch (Exception ex) { SetError(ex.Message); }
    }

    private async Task LoadStoresAsync()
    {
        try
        {
            var stores = await _storeService.GetAllAsync();
            Stores.Clear();
            // A store user can only add/edit staff of their own store; only head office
            // (no store on the user) sees every store plus the Central option.
            var ownStoreId = _authService.CurrentUser?.StoreId;
            if (string.IsNullOrEmpty(ownStoreId))
            {
                Stores.Add(new Store { Id = string.Empty, Name = "— Central (no store) —" });
                foreach (var s in stores) Stores.Add(s);
            }
            else
            {
                foreach (var s in stores.Where(x => x.Id == ownStoreId)) Stores.Add(s);
            }
            SelectedStore ??= Stores.FirstOrDefault();
        }
        catch { /* store list optional */ }
    }

    [RelayCommand]
    public async Task SaveAsync()
    {
        if (IsEditing ? !CanUpdate : !CanCreate)
        {
            SetError("You don't have permission to save staff.");
            return;
        }
        if (string.IsNullOrWhiteSpace(Name) || Name.Trim().Length < 1)
        {
            SetError("Staff name is required.");
            return;
        }
        if (!Name.Any(char.IsLetter))
        {
            SetError("Staff name must contain letters (it cannot be only digits or symbols).");
            return;
        }
        if (SelectedRole == null)
        {
            SetError("Please select a role.");
            return;
        }
        if (!IndianFormats.IsValidMobile(Mobile))
        {
            SetError(IndianFormats.MobileMessage);
            return;
        }
        if (!IndianFormats.IsValidPan(PanNumber))
        {
            SetError(IndianFormats.PanMessage);
            return;
        }
        if (SalaryAmount < 0 || DailyRate < 0 || OvertimeRate < 0 || OpeningAdvance < 0)
        {
            SetError("Salary, daily rate, overtime rate and opening credit cannot be negative.");
            return;
        }
        if (ShiftHours < 1 || ShiftHours > 24)
        {
            SetError("Shift must be between 1 and 24 hours.");
            return;
        }
        if (!string.IsNullOrWhiteSpace(Email) && !Email.Contains('@'))
        {
            SetError("Enter a valid email or leave it blank.");
            return;
        }

        var freq = SelectedFrequency?.Value ?? "monthly";
        var request = new StaffSaveRequest
        {
            Name = Name.Trim(),
            Role = SelectedRole.Value,
            StaffCode = string.IsNullOrWhiteSpace(StaffCode) ? null : StaffCode.Trim(),
            Mobile = NullIfBlank(IndianFormats.NormalizeMobile(Mobile)),
            Email = NullIfBlank(Email),
            StoreId = string.IsNullOrWhiteSpace(SelectedStore?.Id) ? null : SelectedStore!.Id,
            SalaryFrequency = freq,
            SalaryAmount = SalaryAmount,
            DailyRate = DailyRate,
            OvertimeAllowed = OvertimeAllowed,
            OvertimeRate = OvertimeRate,
            IncentiveEligible = IncentiveEligible,
            ShiftMinutes = (int)Math.Round(ShiftHours * 60),
            OpeningAdvance = !IsEditing && CanSetOpeningAdvance && OpeningAdvance > 0 ? OpeningAdvance : null,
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

        SetBusy(true, IsEditing ? "Updating staff…" : "Creating staff…");
        try
        {
            // Status is not part of a save: staff leave / return only through Deactivate / Reactivate.
            var result = IsEditing && !string.IsNullOrEmpty(EditingId)
                ? await _staffService.UpdateAsync(EditingId, request)
                : await _staffService.CreateAsync(request);

            if (result.Success)
            {
                SetBusy(false, IsEditing ? "Staff updated." : "Staff created.");
                ClearForm();
                await LoadStaffAsync();
            }
            else SetError(result.Message.Length > 0 ? result.Message : "Save failed.");
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, StatusMessage); }
    }

    /// <summary>Raised when the operator asks to see one staff member's full details.</summary>
    public event Action<Staff>? ViewRequested;

    [RelayCommand]
    public void ViewStaff(Staff? staff)
    {
        if (staff != null) ViewRequested?.Invoke(staff);
    }

    private static bool? ShowOwned(Window window)
    {
        window.Owner = Application.Current.MainWindow;
        return window.ShowDialog();
    }

    [RelayCommand]
    private async Task DeactivateStaffAsync(Staff? staff)
    {
        if (staff is not { IsActive: true } || !CanUpdate) return;
        var viewModel = new DeactivateStaffViewModel(_staffService, staff);
        if (ShowOwned(new DeactivateStaffWindow(viewModel)) != true) return;
        if (EditingId == staff.Id) ClearForm();
        DialogService.Info(viewModel.ResultMessage, "Staff Deactivated");
        await LoadStaffAsync();
    }

    [RelayCommand]
    private async Task ReactivateStaffAsync(Staff? staff)
    {
        if (staff is not { IsLeft: true } || !CanUpdate) return;
        var viewModel = new ReactivateStaffViewModel(_staffService, staff, _permissions.CanRead(AppModules.StaffSalary));
        var window = new ReactivateStaffWindow(viewModel);
        if (ShowOwned(window) != true) return;
        if (window.OpenSalaryRequested)
        {
            if (viewModel.PendingSalaryMonth is { } month) StaffSalaryViewModel.RequestMonth(month);
            _navigation.NavigateTo("StaffSalary");
            return;
        }
        SetBusy(false, $"{staff.Name} is active again.");
        await LoadStaffAsync();
    }

    [RelayCommand]
    public void EditStaff(Staff? staff)
    {
        if (staff == null) return;
        EditingId = staff.Id;
        IsEditing = true;
        Name = staff.Name;
        StaffCode = staff.StaffCode;
        Mobile = staff.Mobile;
        Email = staff.Email;
        SelectedRole = RoleOptions.FirstOrDefault(o => o.Value == staff.Role) ?? RoleOptions.First();
        SelectedFrequency = FrequencyOptions.FirstOrDefault(o => o.Value == staff.SalaryFrequency) ?? FrequencyOptions.First();
        SelectedStore = staff.StoreRef != null && staff.StoreRef.HasValue
            ? Stores.FirstOrDefault(s => s.Id == staff.StoreRef.Id) ?? Stores.FirstOrDefault()
            : Stores.FirstOrDefault(s => s.Id == string.Empty);
        SalaryAmount = staff.SalaryAmount;
        DailyRate = staff.DailyRate;
        OvertimeAllowed = staff.OvertimeAllowed;
        OvertimeRate = staff.OvertimeRate;
        IncentiveEligible = staff.IncentiveEligible;
        ShiftHours = staff.ShiftMinutes > 0 ? Math.Round(staff.ShiftMinutes / 60m, 2) : 8;
        OpeningAdvance = 0;
        JoiningDate = DateTime.TryParse(staff.JoiningDate, out var jd) ? jd : null;
        BankName = staff.BankName;
        BankAccount = staff.BankAccount;
        Ifsc = staff.Ifsc;
        UpiVpa = staff.UpiVpa;
        PanNumber = staff.PanNumber;
        Address = staff.Address;
        EmergencyContact = staff.EmergencyContact;
        Notes = staff.Notes;
        SetBusy(false, $"Editing: {staff.Name}");
    }

    [RelayCommand]
    public void ClearForm()
    {
        EditingId = string.Empty;
        IsEditing = false;
        Name = string.Empty;
        StaffCode = string.Empty;
        Mobile = string.Empty;
        Email = string.Empty;
        SelectedRole = RoleOptions.FirstOrDefault(o => o.Value == "salesman");
        SelectedFrequency = FrequencyOptions.FirstOrDefault();
        SelectedStore = Stores.FirstOrDefault(s => s.Id == string.Empty) ?? Stores.FirstOrDefault();
        SalaryAmount = 0;
        DailyRate = 0;
        OvertimeAllowed = false;
        OvertimeRate = 0;
        IncentiveEligible = true;
        ShiftHours = 8;
        OpeningAdvance = 0;
        JoiningDate = POS.Client.Helpers.IstDateTime.Today;
        BankName = string.Empty;
        BankAccount = string.Empty;
        Ifsc = string.Empty;
        UpiVpa = string.Empty;
        PanNumber = string.Empty;
        Address = string.Empty;
        EmergencyContact = string.Empty;
        Notes = string.Empty;
        ClearError();
    }

    [RelayCommand] public async Task SearchAsync() { CurrentPage = 1; await LoadStaffAsync(); }

    [RelayCommand]
    public async Task ClearSearchAsync()
    {
        SearchQuery = string.Empty;
        FilterRole = RoleFilters.FirstOrDefault();
        FilterStatus = StatusFilters.FirstOrDefault();
        CurrentPage = 1;
        await LoadStaffAsync();
    }

    [RelayCommand]
    public async Task NextPageAsync()
    {
        if (!HasNextPage) return;
        CurrentPage++;
        await LoadStaffAsync();
    }

    [RelayCommand]
    public async Task PrevPageAsync()
    {
        if (!HasPrevPage) return;
        CurrentPage--;
        await LoadStaffAsync();
    }

    private async Task LoadStaffAsync()
    {
        SetBusy(true, "Loading staff…");
        try
        {
            var paged = await _staffService.GetPagedAsync(
                CurrentPage, PageSize,
                search: NullIfBlank(SearchQuery),
                role: NullIfBlank(FilterRole?.Value),
                status: NullIfBlank(FilterStatus?.Value),
                includePayroll: _permissions.CanRead(AppModules.StaffSalary));
            Staff.Clear();
            foreach (var s in paged.Items) Staff.Add(s);
            TotalCount = paged.TotalCount;
            TotalPages = Math.Max(1, paged.TotalPages);
            HasNextPage = CurrentPage < TotalPages;
            HasPrevPage = CurrentPage > 1;
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    private static string? NullIfBlank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    // ── Export (Excel / PDF) ───────────────────────────────────────────
    public bool CanExport => _permissions.CanExport(AppModules.Staff);

    public string ExportTitle => "Staff Directory";

    public IReadOnlyList<ExportColumn> ExportColumns { get; } = ExportColumnBuilder.For<Staff>()
        .Text("Code", s => s.StaffCode)
        .Text("Name", s => s.Name)
        .Text("Role", s => s.RoleLabel)
        .Text("Store", s => s.StoreName)
        .Text("Mobile", s => s.Mobile)
        .Text("Email", s => s.Email)
        .Text("Pay Type", s => s.SalaryFrequency)
        .Currency("Salary", s => s.SalaryAmount)
        .Currency("Daily Rate", s => s.DailyRate)
        .Currency("Credit", s => s.CreditBalance)
        .Currency("Payable", s => s.PayableToDate)
        .Text("Status", s => s.EmploymentLabel)
        .Build();

    public IReadOnlyList<(string, string)> ExportFilterSummary()
    {
        var list = new List<(string, string)>();
        if (!string.IsNullOrWhiteSpace(SearchQuery)) list.Add(("Search", SearchQuery));
        if (!string.IsNullOrWhiteSpace(FilterRole?.Value)) list.Add(("Role", FilterRole.Label));
        if (!string.IsNullOrWhiteSpace(FilterStatus?.Value)) list.Add(("Status", FilterStatus.Label));
        return list;
    }

    public async Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        var role = string.IsNullOrEmpty(FilterRole?.Value) ? null : FilterRole.Value;
        var status = string.IsNullOrEmpty(FilterStatus?.Value) ? null : FilterStatus.Value;
        var result = await _staffService.GetPagedAsync(page, pageSize, SearchQuery, role, status,
            includePayroll: _permissions.CanRead(AppModules.StaffSalary));
        return new ExportPage(result.Items.Cast<object>().ToList(), result.TotalCount);
    }

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
