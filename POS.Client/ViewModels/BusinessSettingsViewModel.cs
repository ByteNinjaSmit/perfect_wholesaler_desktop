using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

public partial class BusinessSettingsViewModel : BaseViewModel
{
    private readonly IBusinessService _businessService;
    private readonly IPermissionService _permissions;

    // ── Profile ───────────────────────────────────────────────────────
    [ObservableProperty] private string _name        = string.Empty;
    [ObservableProperty] private string _gstin       = string.Empty;
    [ObservableProperty] private string _phone       = string.Empty;
    [ObservableProperty] private string _email       = string.Empty;
    [ObservableProperty] private string _state       = string.Empty;
    [ObservableProperty] private string _city        = string.Empty;
    [ObservableProperty] private string _pincode     = string.Empty;
    [ObservableProperty] private string _fullAddress = string.Empty;

    // ── Feature flags ─────────────────────────────────────────────────
    [ObservableProperty] private bool _enableGST;
    [ObservableProperty] private bool _enableEInvoice;
    [ObservableProperty] private bool _allowNegativeStock;
    [ObservableProperty] private string _businessType = string.Empty;
    [ObservableProperty] private string _industryType = string.Empty;

    // ── Print templates (per document) ────────────────────────────────
    [ObservableProperty] private string _saleInvoiceTemplate    = PrintTemplates.Thermal80mm;
    [ObservableProperty] private string _saleEstimateTemplate   = PrintTemplates.Thermal80mm;
    [ObservableProperty] private string _purchaseTemplate       = PrintTemplates.A5Portrait;
    [ObservableProperty] private string _saleReturnTemplate     = PrintTemplates.Thermal80mm;
    [ObservableProperty] private string _purchaseReturnTemplate = PrintTemplates.A5Portrait;

    public IReadOnlyList<string> TemplateOptions => PrintTemplates.All;

    public bool CanEdit => _permissions.CanUpdate(AppModules.Business);

    public BusinessSettingsViewModel(IBusinessService businessService, IPermissionService permissions)
    {
        _businessService = businessService;
        _permissions = permissions;
    }

    [RelayCommand]
    public async Task InitAsync()
    {
        SetBusy(true, "Loading business profile…");
        try
        {
            var b = await _businessService.GetAsync();
            if (b != null) Populate(b);
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    [RelayCommand]
    public async Task SaveAsync()
    {
        if (!CanEdit)
        {
            SetError("You don't have permission to update business settings.");
            return;
        }
        if (string.IsNullOrWhiteSpace(Name) || Name.Trim().Length < 2)
        {
            SetError("Business name is required (min 2 characters).");
            return;
        }

        SetBusy(true, "Saving business settings…");
        try
        {
            var request = BuildRequest();
            var result = await _businessService.UpdateAsync(request);
            if (result.Success)
            {
                if (result.Data != null) Populate(result.Data);
                SetBusy(false, "Business settings saved.");
            }
            else
            {
                SetError(result.Message.Length > 0 ? result.Message : "Save failed.");
            }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    private void Populate(Business b)
    {
        Name        = b.Name;
        Gstin       = b.Gstin;
        Phone       = b.Phone;
        Email       = b.Email;
        State       = b.Address?.State ?? string.Empty;
        City        = b.Address?.City ?? string.Empty;
        Pincode     = b.Address?.Pincode ?? string.Empty;
        FullAddress = b.Address?.FullAddress ?? string.Empty;

        var s = b.Settings ?? new BusinessSettings();
        EnableGST          = s.EnableGST;
        EnableEInvoice     = s.EnableEInvoice;
        AllowNegativeStock = s.AllowNegativeStock;
        BusinessType       = s.BusinessType;
        IndustryType       = s.IndustryType;

        var ps = s.PrintSettings;
        if (ps != null)
        {
            SaleInvoiceTemplate    = ps.SaleInvoice?.Template    ?? SaleInvoiceTemplate;
            SaleEstimateTemplate   = ps.SaleEstimate?.Template   ?? SaleEstimateTemplate;
            PurchaseTemplate       = ps.Purchase?.Template       ?? PurchaseTemplate;
            SaleReturnTemplate     = ps.SaleReturn?.Template     ?? SaleReturnTemplate;
            PurchaseReturnTemplate = ps.PurchaseReturn?.Template ?? PurchaseReturnTemplate;
        }
    }

    private BusinessUpdateRequest BuildRequest() => new()
    {
        Name  = Name.Trim(),
        Gstin = Gstin.Trim(),
        Phone = Phone.Trim(),
        Email = string.IsNullOrWhiteSpace(Email) ? null : Email.Trim(),
        Address = new EntityAddress
        {
            State       = State.Trim(),
            City        = City.Trim(),
            Pincode     = Pincode.Trim(),
            FullAddress = FullAddress.Trim(),
        },
        Settings = new BusinessSettings
        {
            EnableGST          = EnableGST,
            EnableEInvoice     = EnableEInvoice,
            AllowNegativeStock = AllowNegativeStock,
            BusinessType       = BusinessType.Trim(),
            IndustryType       = IndustryType.Trim(),
            PrintSettings = new PrintSettings
            {
                SaleInvoice    = new PrintModuleSetting { Template = SaleInvoiceTemplate },
                SaleEstimate   = new PrintModuleSetting { Template = SaleEstimateTemplate },
                Purchase       = new PrintModuleSetting { Template = PurchaseTemplate },
                SaleReturn     = new PrintModuleSetting { Template = SaleReturnTemplate },
                PurchaseReturn = new PrintModuleSetting { Template = PurchaseReturnTemplate },
            },
        },
    };
}
