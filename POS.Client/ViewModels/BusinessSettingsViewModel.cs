using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

public partial class BusinessSettingsViewModel : BaseViewModel
{
    private readonly IBusinessService _businessService;
    private readonly IUploadService _uploadService;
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

    // ── GST Settings ──────────────────────────────────────────────────
    [ObservableProperty] private string _gstRegistrationType = "regular";
    [ObservableProperty] private string _gstFilingFrequency = "monthly";
    [ObservableProperty] private int _gstHsnMinDigits = 4;
    [ObservableProperty] private decimal _gstEwayIntraStateMinValue = 50000;
    [ObservableProperty] private bool _gstRcmEnabled;

    public IReadOnlyList<string> GstRegistrationTypeOptions => new[] { "regular", "composition" };
    public IReadOnlyList<string> GstFilingFrequencyOptions => new[] { "monthly", "quarterly" };

    // ── Print templates (per document) ────────────────────────────────
    [ObservableProperty] private string _saleInvoiceTemplate    = PrintTemplates.Thermal80mm;
    [ObservableProperty] private string _saleEstimateTemplate   = PrintTemplates.Thermal80mm;
    [ObservableProperty] private string _purchaseTemplate       = PrintTemplates.A4Portrait;
    [ObservableProperty] private string _saleReturnTemplate     = PrintTemplates.Thermal80mm;
    [ObservableProperty] private string _purchaseReturnTemplate = PrintTemplates.A4Portrait;

    public IReadOnlyList<PrintTemplateOption> TemplateOptions => PrintTemplates.Options;

    // ── Authorised Signatory image ───────────────────────────────────
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSignature))]
    private string _signatureUrl = string.Empty;

    public bool HasSignature => !string.IsNullOrWhiteSpace(SignatureUrl);

    public bool CanEdit => _permissions.CanUpdate(AppModules.Business);

    // ── Printer & PDF (per PC, saved locally - not part of the business profile) ──
    public const string DefaultPrinterLabel = "(Windows default printer)";
    public IReadOnlyList<string> PrinterOptions { get; private set; } = new[] { DefaultPrinterLabel };
    [ObservableProperty] private string _selectedPrinter = DefaultPrinterLabel;
    [ObservableProperty] private bool _alwaysSavePdf;
    [ObservableProperty] private bool _directPrint = true;
    [ObservableProperty] private string _pdfFolder = string.Empty;
    [ObservableProperty] private string _printerInfo = string.Empty;
    public string DefaultPdfFolder => PrintOutputSettings.DefaultPdfFolder;

    private void LoadPrinterSettings()
    {
        var names = PrintOutput.GetPhysicalPrinterNames();
        PrinterOptions = new[] { DefaultPrinterLabel }.Concat(names).ToList();
        OnPropertyChanged(nameof(PrinterOptions));
        SelectedPrinter = !string.IsNullOrWhiteSpace(PrintOutputSettings.PrinterName)
                          && names.Contains(PrintOutputSettings.PrinterName, StringComparer.OrdinalIgnoreCase)
            ? PrintOutputSettings.PrinterName : DefaultPrinterLabel;
        AlwaysSavePdf = PrintOutputSettings.AlwaysSavePdf;
        DirectPrint = PrintOutputSettings.DirectPrint;
        PdfFolder = PrintOutputSettings.PdfFolder;
        PrinterInfo = names.Count == 0
            ? "No physical printer found on this PC - every print is saved as a PDF."
            : $"{names.Count} printer(s) found. Current output: {PrintOutput.StatusText()}.";
    }

    [RelayCommand]
    private void SavePrinterSettings()
    {
        try
        {
            var printer = SelectedPrinter == DefaultPrinterLabel ? string.Empty : SelectedPrinter;
            var folder = string.Equals(PdfFolder?.Trim(), DefaultPdfFolder, StringComparison.OrdinalIgnoreCase) ? string.Empty : PdfFolder;
            PrintOutputSettings.SaveLocal(printer, folder, AlwaysSavePdf, DirectPrint);
            Services.PrinterStatusMonitor.Instance.Refresh();
            PdfFolder = PrintOutputSettings.PdfFolder;
            PrinterInfo = $"Saved. Current output: {PrintOutput.StatusText()}.";
        }
        catch (Exception ex) { SetError("Could not save printer settings: " + ex.Message); }
    }

    [RelayCommand]
    private void TestPrint(string? kind)
    {
        // Test exactly what is on screen: the printer choices are saved first.
        SavePrinterSettings();
        TestPrintRunner.Run(kind);
    }

    [RelayCommand] private void OpenPdfFolder() => PrintOutput.OpenPdfFolder();
    [RelayCommand] private void RefreshPrinters() => LoadPrinterSettings();

    public BusinessSettingsViewModel(
        IBusinessService businessService,
        IUploadService uploadService,
        IPermissionService permissions)
    {
        _businessService = businessService;
        _uploadService = uploadService;
        _permissions = permissions;
        LoadPrinterSettings();
    }

    [RelayCommand]
    private async Task UploadSignatureAsync()
    {
        if (!CanEdit) { SetError("You don't have permission to update business settings."); return; }
        var path = DialogService.PickImage("Select the Authorised Signatory image");
        if (string.IsNullOrWhiteSpace(path)) return;

        SetBusy(true, "Uploading signature…");
        try
        {
            var result = await _uploadService.UploadImageAsync(path, "signatures");
            if (!result.Success || result.Data == null || string.IsNullOrWhiteSpace(result.Data.Url))
            {
                SetError(result.Message.Length > 0 ? result.Message : "Upload failed.");
                return;
            }
            SignatureUrl = result.Data.Url;
            await PersistAsync("Signature uploaded.");
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, StatusMessage); }
    }

    [RelayCommand]
    private async Task RemoveSignatureAsync()
    {
        if (!CanEdit) { SetError("You don't have permission to update business settings."); return; }
        if (!HasSignature) return;
        if (!DialogService.Confirm("Remove the Authorised Signatory image?", "Remove Signature")) return;
        SignatureUrl = string.Empty;
        await PersistAsync("Signature removed.");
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

        await PersistAsync("Business settings saved.");
    }

    /// <summary>Push the current form (incl. signature URL) to the server.</summary>
    private async Task PersistAsync(string okMessage)
    {
        SetBusy(true, "Saving business settings…");
        try
        {
            var result = await _businessService.UpdateAsync(BuildRequest());
            if (result.Success)
            {
                if (result.Data != null) Populate(result.Data);
                PrintBranding.SetBusinessSignature(SignatureUrl);
                PrintTemplateSettings.Set(BuildRequest().Settings?.PrintSettings);
                SetBusy(false, okMessage);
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
        SignatureUrl = b.Signature ?? string.Empty;

        var s = b.Settings ?? new BusinessSettings();
        EnableGST          = s.EnableGST;
        EnableEInvoice     = s.EnableEInvoice;
        AllowNegativeStock = s.AllowNegativeStock;
        BusinessType       = s.BusinessType;
        IndustryType       = s.IndustryType;

        var gst = s.Gst ?? new GstSettings();
        GstRegistrationType        = string.IsNullOrWhiteSpace(gst.RegistrationType) ? "regular" : gst.RegistrationType;
        GstFilingFrequency         = string.IsNullOrWhiteSpace(gst.FilingFrequency) ? "monthly" : gst.FilingFrequency;
        GstHsnMinDigits            = gst.HsnMinDigits > 0 ? gst.HsnMinDigits : 4;
        GstEwayIntraStateMinValue  = gst.EwayIntraStateMinValue > 0 ? gst.EwayIntraStateMinValue : 50000;
        GstRcmEnabled              = gst.RcmEnabled;

        var ps = s.PrintSettings;
        if (ps != null)
        {
            // Normalize: legacy "a5_*" / "a4_*" ids both map onto the A4 options.
            SaleInvoiceTemplate    = PrintTemplates.Normalize(ps.SaleInvoice?.Template)    ?? SaleInvoiceTemplate;
            SaleEstimateTemplate   = PrintTemplates.Normalize(ps.SaleEstimate?.Template)   ?? SaleEstimateTemplate;
            PurchaseTemplate       = PrintTemplates.Normalize(ps.Purchase?.Template)       ?? PurchaseTemplate;
            SaleReturnTemplate     = PrintTemplates.Normalize(ps.SaleReturn?.Template)     ?? SaleReturnTemplate;
            PurchaseReturnTemplate = PrintTemplates.Normalize(ps.PurchaseReturn?.Template) ?? PurchaseReturnTemplate;
        }
    }

    private BusinessUpdateRequest BuildRequest() => new()
    {
        Name  = Name.Trim(),
        Gstin = Gstin.Trim(),
        Phone = Phone.Trim(),
        Email = string.IsNullOrWhiteSpace(Email) ? null : Email.Trim(),
        Signature = SignatureUrl.Trim(),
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
            Gst = new GstSettings
            {
                RegistrationType       = GstRegistrationType,
                FilingFrequency        = GstFilingFrequency,
                HsnMinDigits           = GstHsnMinDigits,
                EwayIntraStateMinValue = GstEwayIntraStateMinValue,
                RcmEnabled             = GstRcmEnabled,
            },
        },
    };
}
