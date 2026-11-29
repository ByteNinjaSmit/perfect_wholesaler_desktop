using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;

namespace POS.Client.ViewModels;

public partial class PartyViewModel : BaseViewModel, IExportableList
{
    private readonly IPartyService _partyService;
    private readonly IPermissionService _permissions;
    private readonly ITabularExportService _exporter;

    // ── Form fields ───────────────────────────────────────────────────
    [ObservableProperty] private string  _editingId      = string.Empty;
    [ObservableProperty] private bool    _isEditing;
    [ObservableProperty] private string  _name           = string.Empty;
    [ObservableProperty] private string  _type           = "supplier";
    [ObservableProperty] private string  _mobile         = string.Empty;
    [ObservableProperty] private string  _email          = string.Empty;
    [ObservableProperty] private string  _gstin          = string.Empty;
    [ObservableProperty] private string  _pan            = string.Empty;
    [ObservableProperty] private string  _state          = string.Empty;
    [ObservableProperty] private string  _city           = string.Empty;
    [ObservableProperty] private string  _pincode        = string.Empty;
    [ObservableProperty] private string  _fullAddress    = string.Empty;
    [ObservableProperty] private decimal _creditLimit;
    [ObservableProperty] private decimal _creditPeriod;
    [ObservableProperty] private decimal _openingBalance;
    [ObservableProperty] private string  _balanceType    = "to_collect";
    [ObservableProperty] private bool    _isActive       = true;

    // ── List / search / pagination ────────────────────────────────────
    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private string _filterType  = "All";
    [ObservableProperty] private int    _currentPage = 1;
    [ObservableProperty] private int    _totalPages  = 1;
    [ObservableProperty] private int    _totalCount;
    [ObservableProperty] private bool   _hasNextPage;
    [ObservableProperty] private bool   _hasPrevPage;

    private const int PageSize = 30;

    // Party master is supplier-only.
    public List<string> Types        { get; } = new() { "supplier" };
    public List<string> FilterTypes  { get; } = new() { "All", "supplier" };
    public List<string> BalanceTypes { get; } = new() { "to_pay", "to_collect" };

    public ObservableCollection<Party> Parties { get; } = new();

    public PartyViewModel(IPartyService partyService, IPermissionService permissions, ITabularExportService exporter)
    {
        _partyService = partyService;
        _permissions = permissions;
        _exporter = exporter;
    }

    // ═══════════════════════════════════════════════════════════════════
    // INIT
    // ═══════════════════════════════════════════════════════════════════

    [RelayCommand]
    public async Task InitAsync()
    {
        await LoadPartiesAsync();
    }

    // ═══════════════════════════════════════════════════════════════════
    // SAVE / UPDATE
    // ═══════════════════════════════════════════════════════════════════

    [RelayCommand]
    public async Task SavePartyAsync()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            MessageBox.Show("Party name is required.", "Validation",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var formatError =
            !IndianFormats.IsValidMobile(Mobile) ? IndianFormats.MobileMessage :
            !IndianFormats.IsValidGstin(Gstin)   ? IndianFormats.GstinMessage  :
            !IndianFormats.IsValidPan(Pan)       ? IndianFormats.PanMessage    : null;
        if (formatError != null)
        {
            MessageBox.Show(formatError, "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        SetBusy(true, IsEditing ? "Updating party…" : "Saving party…");
        try
        {
            var party = BuildParty();
            ApiResponse<Party> result;

            if (IsEditing && !string.IsNullOrEmpty(EditingId))
            {
                party.Id = EditingId;
                result = await _partyService.UpdateAsync(party);
            }
            else
            {
                result = await _partyService.CreateAsync(party);
            }

            if (result.Success)
            {
                SetBusy(false, IsEditing ? "Party updated." : "Party saved.");
                ClearForm();
                await LoadPartiesAsync();
            }
            else
            {
                SetError(result.Message.Length > 0 ? result.Message : "Save failed.");
            }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    // ═══════════════════════════════════════════════════════════════════
    // CLEAR FORM
    // ═══════════════════════════════════════════════════════════════════

    public void PrepareNewSupplier()
    {
        ClearForm();
        Type = "supplier";
    }

    [RelayCommand]
    public void ClearForm()
    {
        EditingId      = string.Empty;
        IsEditing      = false;
        Name           = string.Empty;
        Type           = "supplier";
        Mobile         = string.Empty;
        Email          = string.Empty;
        Gstin          = string.Empty;
        Pan            = string.Empty;
        State          = string.Empty;
        City           = string.Empty;
        Pincode        = string.Empty;
        FullAddress    = string.Empty;
        CreditLimit    = 0;
        CreditPeriod   = 0;
        OpeningBalance = 0;
        BalanceType    = "to_collect";
        IsActive       = true;
        ClearError();
    }

    // ═══════════════════════════════════════════════════════════════════
    // EDIT (load party into form)
    // ═══════════════════════════════════════════════════════════════════

    [RelayCommand]
    public void EditParty(Party? party)
    {
        if (party == null) return;
        EditingId      = party.Id;
        IsEditing      = true;
        Name           = party.Name;
        Type           = party.Type.Length > 0 ? party.Type : "supplier";
        Mobile         = party.Mobile;
        Email          = party.Email;
        Gstin          = party.Gstin;
        Pan            = party.Pan;
        State          = party.Address.Billing.State;
        City           = party.Address.Billing.City;
        Pincode        = party.Address.Billing.Pincode;
        FullAddress    = party.Address.Billing.FullAddress;
        CreditLimit    = party.CreditLimit;
        CreditPeriod   = party.CreditPeriod;
        OpeningBalance = party.OpeningBalance;
        BalanceType    = party.BalanceType.Length > 0 ? party.BalanceType : "to_collect";
        IsActive       = party.IsActive;
        SetBusy(false, $"Editing: {party.Name}");
    }

    // ═══════════════════════════════════════════════════════════════════
    // TOGGLE ACTIVE / INACTIVE
    // ═══════════════════════════════════════════════════════════════════

    [RelayCommand]
    public async Task ToggleActiveAsync(Party? party)
    {
        if (party == null) return;

        string action = party.IsActive ? "Deactivate" : "Activate";
        var confirm = MessageBox.Show(
            $"{action} party '{party.Name}'?",
            $"Confirm {action}",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes) return;

        SetBusy(true, $"{action}ing…");
        try
        {
            var updated = new Party
            {
                Id             = party.Id,
                Name           = party.Name,
                Type           = party.Type,
                Roles          = party.Roles,
                Mobile         = party.Mobile,
                Email          = party.Email,
                Gstin          = party.Gstin,
                Pan            = party.Pan,
                Address        = party.Address,
                CreditLimit    = party.CreditLimit,
                CreditPeriod   = party.CreditPeriod,
                OpeningBalance = party.OpeningBalance,
                BalanceType    = party.BalanceType,
                IsActive       = !party.IsActive,
            };
            var result = await _partyService.UpdateAsync(updated);
            if (result.Success)
            {
                SetBusy(false, $"Party {action.ToLower()}d.");
                await LoadPartiesAsync();
                if (IsEditing && EditingId == party.Id) ClearForm();
            }
            else { SetError(result.Message.Length > 0 ? result.Message : $"{action} failed."); }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    // ═══════════════════════════════════════════════════════════════════
    // DELETE (kept for backend compatibility; not exposed in UI)
    // ═══════════════════════════════════════════════════════════════════

    [RelayCommand]
    public async Task DeletePartyAsync(Party? party)
    {
        if (party == null) return;
        var confirm = MessageBox.Show(
            $"Delete party '{party.Name}'?",
            "Confirm Delete",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes) return;

        SetBusy(true, "Deleting…");
        try
        {
            var result = await _partyService.DeleteAsync(party.Id);
            if (result.Success)
            {
                SetBusy(false, "Deleted.");
                await LoadPartiesAsync();
                if (IsEditing && EditingId == party.Id) ClearForm();
            }
            else { SetError(result.Message.Length > 0 ? result.Message : "Delete failed."); }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    // ═══════════════════════════════════════════════════════════════════
    // SEARCH / FILTER
    // ═══════════════════════════════════════════════════════════════════

    [RelayCommand]
    public async Task SearchAsync()
    {
        CurrentPage = 1;
        await LoadPartiesAsync();
    }

    [RelayCommand]
    public async Task ClearSearchAsync()
    {
        SearchQuery = string.Empty;
        FilterType  = "All";
        CurrentPage = 1;
        await LoadPartiesAsync();
    }

    partial void OnFilterTypeChanged(string value)
    {
        CurrentPage = 1;
        _ = LoadPartiesAsync();
    }

    // ═══════════════════════════════════════════════════════════════════
    // PAGINATION
    // ═══════════════════════════════════════════════════════════════════

    [RelayCommand]
    public async Task NextPageAsync()
    {
        if (!HasNextPage) return;
        CurrentPage++;
        await LoadPartiesAsync();
    }

    [RelayCommand]
    public async Task PrevPageAsync()
    {
        if (!HasPrevPage) return;
        CurrentPage--;
        await LoadPartiesAsync();
    }

    // ═══════════════════════════════════════════════════════════════════
    // LOAD LIST
    // ═══════════════════════════════════════════════════════════════════

    private async Task LoadPartiesAsync()
    {
        SetBusy(true, "Loading…");
        try
        {
            var typeFilter = FilterType == "All" ? null : FilterType;
            var search     = string.IsNullOrWhiteSpace(SearchQuery) ? null : SearchQuery.Trim();

            var paged = await _partyService.GetAllAsync(CurrentPage, PageSize, search, typeFilter);
            Parties.Clear();
            foreach (var p in paged.Items) Parties.Add(p);
            TotalCount  = paged.TotalCount;
            TotalPages  = Math.Max(1, paged.TotalPages);
            HasNextPage = CurrentPage < TotalPages;
            HasPrevPage = CurrentPage > 1;
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    // ═══════════════════════════════════════════════════════════════════
    // HELPERS
    // ═══════════════════════════════════════════════════════════════════

    private Party BuildParty() => new()
    {
        Name           = Name.Trim(),
        Type           = Type,
        Roles          = new List<string> { Type },
        Mobile         = IndianFormats.NormalizeMobile(Mobile),
        Email          = Email.Trim(),
        Gstin          = Gstin.Trim().ToUpperInvariant(),
        Pan            = Pan.Trim().ToUpperInvariant(),
        Address        = new PartyAddress
        {
            Billing = new PartyAddressLine
            {
                State       = State.Trim(),
                City        = City.Trim(),
                Pincode     = Pincode.Trim(),
                FullAddress = FullAddress.Trim(),
            },
        },
        CreditLimit    = CreditLimit,
        CreditPeriod   = CreditPeriod,
        OpeningBalance = OpeningBalance,
        BalanceType    = BalanceType,
        IsActive       = IsActive,
    };

    // ── Export (Excel / PDF) ───────────────────────────────────────────
    private string? _exportSearch;
    private string? _exportType;

    public bool CanExport => _permissions.CanExport(AppModules.Parties);

    /// <summary>Entry point to WhatsApp payment reminders; same Parties permission the ledger balances use.</summary>
    public bool CanSendReminders => _permissions.CanRead(AppModules.Parties);

    public string ExportTitle => "Parties";

    public IReadOnlyList<ExportColumn> ExportColumns { get; } = ExportColumnBuilder.For<Party>()
        .Text("Name", r => r.Name)
        .Text("Type", r => r.Type)
        .Text("Mobile", r => r.Mobile)
        .Text("GSTIN", r => r.Gstin)
        .Text("City", r => r.Address?.Billing?.City)
        .Text("State", r => r.Address?.Billing?.State)
        .Currency("Opening Bal", r => r.OpeningBalance)
        .Text("Bal Type", r => r.BalanceType)
        .Boolean("Active", r => r.IsActive)
        .Build();

    public IReadOnlyList<(string, string)> ExportFilterSummary()
    {
        var summary = new List<(string, string)>();
        if (!string.IsNullOrWhiteSpace(_exportSearch)) summary.Add(("Search", _exportSearch));
        if (!string.IsNullOrWhiteSpace(_exportType)) summary.Add(("Type", _exportType));
        return summary;
    }

    public void BeginExport()
    {
        _exportSearch = string.IsNullOrWhiteSpace(SearchQuery) ? null : SearchQuery.Trim();
        _exportType = FilterType == "All" ? null : FilterType;
    }

    public async Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        var paged = await _partyService.GetAllAsync(page, pageSize, _exportSearch, _exportType);
        return new ExportPage(paged.Items.Cast<object>().ToList(), paged.TotalCount);
    }

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
