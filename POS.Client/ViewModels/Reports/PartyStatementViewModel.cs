using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>One entry of the party-kind combo (customers owing money vs suppliers).</summary>
public sealed class StatementKindOption
{
    public string Label { get; init; } = string.Empty;
    public string Value { get; init; } = string.Empty;
    public StatementKindOption(string label, string value) { Label = label; Value = value; }
}

/// <summary>
/// Party (customer / supplier) account statement: pick a party, choose a date range, then
/// view the ledger, print it through the shared print pipeline, save the server-rendered PDF,
/// or send it on WhatsApp.
///
/// Party picker: suppliers come from the party master (<see cref="IPartyService"/>, server-side
/// search); customers come from <see cref="IPaymentReminderService.GetOverdueAsync"/> (the only
/// customer list the API exposes — customers with an outstanding balance), filtered client-side.
/// Print / PDF / WhatsApp always act on the statement that is currently displayed.
/// RBAC: the screen needs Parties READ (nav guard); the WhatsApp button also needs Parties UPDATE.
/// </summary>
public partial class PartyStatementViewModel : BaseViewModel
{
    private const int FyStartMonth = 4;
    private const string FallbackBusinessName = "Perfect Wholesaler";
    private const string PrintTitle = "Statement of Account";
    private const string PdfDialogTitle = "Save party statement PDF";
    private const string EmptyPartyMessage = "Select a party first.";

    private readonly IPartyStatementService _statements;
    private readonly IPartyService _partyService;
    private readonly IPaymentReminderService _reminderService;
    private readonly IPermissionService _permissions;
    private readonly IAuthService _auth;
    private readonly ICashBankService _cashBank;
    private readonly INavigationService _navigation;

    // The party + range the displayed statement was loaded for (what Print / PDF / WhatsApp act on).
    private string _loadedPartyId = string.Empty;
    private DateTime _loadedFrom;
    private DateTime _loadedTo;

    private List<OverdueCustomer>? _customerCache;

    // ── Party picker ───────────────────────────────────────────
    public ObservableCollection<StatementKindOption> KindOptions { get; } = new()
    {
        new("Customers (owing)", PartyStatementConstants.KindCustomer),
        new("Suppliers", PartyStatementConstants.KindSupplier),
    };
    [ObservableProperty] private StatementKindOption? _selectedKind;
    [ObservableProperty] private string _searchText = string.Empty;
    public ObservableCollection<StatementPartyOption> PartyOptions { get; } = new();
    [ObservableProperty] private StatementPartyOption? _selectedParty;

    // ── Date range ─────────────────────────────────────────────
    [ObservableProperty] private DateTime _dateFrom = DefaultFrom();
    [ObservableProperty] private DateTime _dateTo = IstDateTime.Today;

    // True until the operator picks an end date; a default end date follows the IST day when the
    // screen is reopened after midnight (the app stays open overnight).
    private bool _dateToIsDefault = true;
    partial void OnDateToChanged(DateTime value) { if (value.Date != IstDateTime.Today) _dateToIsDefault = false; }

    // ── Result ─────────────────────────────────────────────────
    public ObservableCollection<PartyStatementRow> Rows { get; } = new();
    [ObservableProperty] private PartyStatement _statement = new();
    [ObservableProperty] private bool _hasStatement;
    [ObservableProperty] private bool _hasRows;

    public string PeriodText => HasStatement
        ? $"{Statement.PeriodFrom.ToString(PartyStatementConstants.DisplayDateFormat, CultureInfo.InvariantCulture)} to " +
          Statement.PeriodTo.ToString(PartyStatementConstants.DisplayDateFormat, CultureInfo.InvariantCulture)
        : string.Empty;

    public bool ShowEmptyState => !HasStatement && !IsBusy;

    // ── Outstanding / settlement summary ───────────────────────
    private const decimal DueEpsilon = 0.01m;
    private bool IsSupplierStatement => Statement.Party.Type == PartyStatementConstants.KindSupplier;

    /// <summary>What is still unpaid at the end of the loaded period.</summary>
    public decimal Outstanding => Statement.ClosingBalance;
    public bool HasOutstanding => HasStatement && Outstanding > DueEpsilon;
    public string OutstandingCaption => IsSupplierStatement ? "We owe the supplier (payable)" : "Customer owes us (receivable)";
    public string PaidCaption => IsSupplierStatement ? "Paid / settled" : "Received / settled";
    public string BilledCaption => IsSupplierStatement ? "Purchases billed" : "Sales billed";
    public string SettleButtonText => IsSupplierStatement ? "💳  Pay Supplier" : "💰  Receive Payment";
    public string ExchangeButtonText => IsSupplierStatement ? "🔁  Exchange Goods (Purchase Return)" : "🔁  Exchange Goods (Sale Return)";

    /// <summary>Settle needs Parties UPDATE (same gate as the WhatsApp send) and something outstanding.</summary>
    public bool CanSettle => CanSendWhatsApp && HasOutstanding;
    public bool CanExchange => CanSendWhatsApp && HasStatement;

    private void NotifySettlementState()
    {
        OnPropertyChanged(nameof(Outstanding));
        OnPropertyChanged(nameof(HasOutstanding));
        OnPropertyChanged(nameof(OutstandingCaption));
        OnPropertyChanged(nameof(PaidCaption));
        OnPropertyChanged(nameof(BilledCaption));
        OnPropertyChanged(nameof(SettleButtonText));
        OnPropertyChanged(nameof(ExchangeButtonText));
        OnPropertyChanged(nameof(CanSettle));
        OnPropertyChanged(nameof(CanExchange));
    }

    /// <summary>Raised with a ready settlement dialog; the view hosts it in a window.</summary>
    public event Action<SaleSettlementViewModel>? SettleRequested;

    /// <summary>Raised with the statement print job; the view shows it in the standard print preview (Print / Save PDF).</summary>
    public event Action<PrintJob>? PrintPreviewRequested;

    // ── RBAC ───────────────────────────────────────────────────
    /// <summary>Sending a statement to a party is an UPDATE on Parties (super admin bypasses in the service).</summary>
    public bool CanSendWhatsApp => _permissions.CanUpdate(AppModules.Parties);

    public PartyStatementViewModel(
        IPartyStatementService statements,
        IPartyService partyService,
        IPaymentReminderService reminderService,
        IPermissionService permissions,
        IAuthService auth,
        ICashBankService cashBank,
        INavigationService navigation)
    {
        _cashBank = cashBank;
        _navigation = navigation;
        _statements = statements;
        _partyService = partyService;
        _reminderService = reminderService;
        _permissions = permissions;
        _auth = auth;
        _selectedKind = KindOptions[0];

        // IsBusy lives on BaseViewModel, so the empty-state flag follows it via PropertyChanged.
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(IsBusy)) OnPropertyChanged(nameof(ShowEmptyState));
        };
    }

    private static DateTime DefaultFrom()
    {
        var today = IstDateTime.Today;
        var year = today.Month >= FyStartMonth ? today.Year : today.Year - 1;
        return new DateTime(year, FyStartMonth, 1);
    }

    partial void OnHasStatementChanged(bool value)
    {
        NotifySettlementState();
        OnPropertyChanged(nameof(PeriodText));
        OnPropertyChanged(nameof(ShowEmptyState));
    }

    partial void OnSelectedKindChanged(StatementKindOption? value)
    {
        _customerCache = null;
        PartyOptions.Clear();
        SelectedParty = null;
        _ = SearchPartiesAsync();
    }

    partial void OnSelectedPartyChanged(StatementPartyOption? value) => ClearStatement();

    // ═══════════════════════════════════════════════════════════
    // INIT + PARTY SEARCH
    // ═══════════════════════════════════════════════════════════
    /// <summary>
    /// Deep link from the header quick-search: the next <see cref="InitAsync"/> selects this
    /// customer (a SaleCustomer id) and loads its statement, even if it is not in the owing list.
    /// </summary>
    public void PreselectCustomer(string customerId, string name, string mobile)
    {
        if (string.IsNullOrWhiteSpace(customerId)) return;
        _preselect = new StatementPartyOption
        {
            PartyId = customerId, Name = name, Mobile = mobile, Kind = PartyStatementConstants.KindCustomer,
        };
    }

    private StatementPartyOption? _preselect;

    [RelayCommand]
    public async Task InitAsync()
    {
        if (_dateToIsDefault) DateTo = IstDateTime.Today;
        await SearchPartiesAsync();

        var pre = _preselect;
        _preselect = null;
        if (pre == null) return;

        var match = PartyOptions.FirstOrDefault(o => o.PartyId == pre.PartyId);
        if (match == null)
        {
            PartyOptions.Insert(0, pre);
            match = pre;
        }
        SelectedParty = match;
        await LoadAsync();
    }

    [RelayCommand]
    public async Task SearchPartiesAsync()
    {
        try
        {
            var term = SearchText?.Trim() ?? string.Empty;
            var options = SelectedKind?.Value == PartyStatementConstants.KindSupplier
                ? await FindSuppliersAsync(term)
                : await FindCustomersAsync(term);

            var keepId = SelectedParty?.PartyId;
            PartyOptions.Clear();
            foreach (var o in options) PartyOptions.Add(o);
            SelectedParty = PartyOptions.FirstOrDefault(o => o.PartyId == keepId)
                            ?? (PartyOptions.Count == 1 ? PartyOptions[0] : null);
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
    }

    private async Task<List<StatementPartyOption>> FindSuppliersAsync(string term)
    {
        var page = await _partyService.GetAllAsync(1, PartyStatementConstants.PartySearchPageSize,
            string.IsNullOrWhiteSpace(term) ? null : term);
        return page.Items
            .Select(p => new StatementPartyOption
            {
                PartyId = p.Id, Name = p.Name, Mobile = p.Mobile, Kind = PartyStatementConstants.KindSupplier,
            })
            .ToList();
    }

    private async Task<List<StatementPartyOption>> FindCustomersAsync(string term)
    {
        _customerCache ??= await _reminderService.GetOverdueAsync();
        return _customerCache
            .Where(c => term.Length == 0
                        || c.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                        || c.Mobile.Contains(term, StringComparison.OrdinalIgnoreCase))
            .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .Select(c => new StatementPartyOption
            {
                PartyId = c.PartyId, Name = c.Name, Mobile = c.Mobile, Kind = PartyStatementConstants.KindCustomer,
            })
            .ToList();
    }

    // ═══════════════════════════════════════════════════════════
    // LOAD
    // ═══════════════════════════════════════════════════════════
    [RelayCommand]
    public async Task LoadAsync()
    {
        if (SelectedParty == null) { DialogService.Warning(EmptyPartyMessage); return; }
        if (!ValidateRange()) return;

        var partyId = SelectedParty.PartyId;
        var from = DateFrom.Date;
        var to = DateTo.Date;

        SetBusy(true, "Loading statement…");
        try
        {
            var data = await _statements.GetStatementAsync(partyId, from, to);

            Rows.Clear();
            foreach (var row in data.Rows) Rows.Add(row);
            Statement = data;
            NotifySettlementState();
            HasRows = Rows.Count > 0;
            HasStatement = true;
            _loadedPartyId = partyId;
            _loadedFrom = from;
            _loadedTo = to;
            OnPropertyChanged(nameof(PeriodText));
            SetBusy(false);
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
    }

    /// <summary>Pay the supplier / receive from the customer through Cash &amp; Bank accounts.</summary>
    [RelayCommand]
    private async Task SettleAsync()
    {
        if (!HasStatement || SelectedParty == null || !CanSettle) return;
        SetBusy(true, "Checking outstanding…");
        try
        {
            // The server settles against what is owed today, whatever period is on screen.
            var today = IstDateTime.Today;
            var current = await _statements.GetStatementAsync(_loadedPartyId, DefaultFrom(), today);
            SetBusy(false);
            var due = current.ClosingBalance;
            if (due <= DueEpsilon)
            {
                DialogService.Info("Nothing is outstanding for this party.", "Settlement");
                return;
            }

            var supplier = IsSupplierStatement;
            var partyId = _loadedPartyId;
            var detail = new SaleDetail
            {
                Id = partyId,
                BillNo = current.Party.Name,
                StoreId = _auth.CurrentUser?.StoreId ?? string.Empty,
                Customer = new SaleCustomerNested { Name = current.Party.Name, Mobile = current.Party.Mobile },
                // Billed (incl. opening) minus settled = what is outstanding now.
                Summary = new SaleSummaryNested
                {
                    GrandTotal = current.OpeningBalance + current.Totals.Debit,
                    FinalAmount = current.OpeningBalance + current.Totals.Debit,
                },
                PaidAmount = current.Totals.Credit,
            };
            var settlement = new SaleSettlementViewModel(
                async req =>
                {
                    var r = await _statements.SettleAsync(partyId, req);
                    return (r.Success, r.Message);
                },
                _cashBank, detail,
                accountStoreId: string.IsNullOrWhiteSpace(detail.StoreId) ? null : detail.StoreId,
                accountFilter: null)
            {
                OutstandingCaption = supplier ? "Outstanding to pay the supplier" : "Outstanding to receive from the customer",
                TotalCaption = supplier ? "Total billed by supplier: Rs. " : "Total billed to customer: Rs. ",
                PaidCaption = supplier ? "Already paid: Rs. " : "Already received: Rs. ",
            };
            SettleRequested?.Invoke(settlement);
        }
        catch (Exception ex) { SetError(ex.Message); }
    }

    /// <summary>Settle with goods: open the matching return screen (exchange settlement).</summary>
    [RelayCommand]
    private void ExchangeGoods()
    {
        if (!CanExchange) return;
        _navigation.NavigateTo(IsSupplierStatement ? "PurchaseReturn" : "SaleReturn");
    }

    /// <summary>Reload the statement after a settlement was posted.</summary>
    public Task RefreshAfterSettlementAsync() => LoadAsync();

    private bool ValidateRange()
    {
        if (DateFrom.Date <= DateTo.Date) return true;
        DialogService.Warning("The From date cannot be after the To date.");
        return false;
    }

    private void ClearStatement()
    {
        Rows.Clear();
        Statement = new PartyStatement();
        HasRows = false;
        HasStatement = false;
        NotifySettlementState();
        _loadedPartyId = string.Empty;
    }

    // ═══════════════════════════════════════════════════════════
    // PRINT — shared PrintOutput pipeline (printer dialog, PDF fallback)
    // ═══════════════════════════════════════════════════════════
    [RelayCommand]
    private void Print()
    {
        if (!HasStatement) return;
        try
        {
            var doc = BuildPrintDocument();
            var user = _auth.CurrentUser;
            var business = string.IsNullOrWhiteSpace(PrintBranding.BusinessName) ? FallbackBusinessName : PrintBranding.BusinessName;
            var by = string.IsNullOrWhiteSpace(user?.FullName) ? user?.Username : user.FullName;
            var header = new ExportHeader(business, PrintBranding.BusinessGstin, by ?? string.Empty, ExportFormatting.NowIst());

            var job = new PrintJob
            {
                Title = $"{PrintTitle} - {Statement.Party.Name}",
                FileStem = doc.FileSlug,
                Paper = PrintPaper.A4,
                NoDialog = true,
                Paginator = new PdfTablePaginator(doc, header),
            };
            if (PrintPreviewRequested != null) PrintPreviewRequested.Invoke(job);
            else PrintOutput.Print(job);
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
    }

    // Six columns keeps the paginator in portrait (the printer ticket is portrait).
    private static readonly IReadOnlyList<ExportColumn> PrintColumns = ExportColumnBuilder.For<PartyStatementRow>()
        .Text("Date", r => ExportFormatting.FormatDate(r.Date))
        .Text("Ref No", r => r.RefNo)
        .Text("Particulars", r => r.Particulars)
        .Currency("Debit", r => r.Debit, ExportTotal.Sum)
        .Currency("Credit", r => r.Credit, ExportTotal.Sum)
        .Currency("Balance", r => r.Balance)
        .Build();

    private ExportDocument BuildPrintDocument()
    {
        var s = Statement;
        var filters = new List<(string, string)> { ("Party", s.Party.Name) };
        if (!string.IsNullOrWhiteSpace(s.Party.Mobile)) filters.Add(("Mobile", s.Party.Mobile));
        if (!string.IsNullOrWhiteSpace(s.Party.Gstin)) filters.Add(("GSTIN", s.Party.Gstin));
        filters.Add(("Period", $"{ExportFormatting.FormatDate(s.PeriodFrom)} to {ExportFormatting.FormatDate(s.PeriodTo)}"));
        filters.Add(("Opening Balance", ExportFormatting.FormatInr(s.OpeningBalance)));
        filters.Add(("Closing Balance", ExportFormatting.FormatInr(s.ClosingBalance)));

        var sheet = new ExportSheet(PrintTitle, PrintColumns, Rows.Cast<object>().ToList());
        return new ExportDocument(PrintTitle, PartyStatementConstants.FileSlug, filters, new[] { sheet });
    }

    // ═══════════════════════════════════════════════════════════
    // SAVE PDF — server-rendered statement
    // ═══════════════════════════════════════════════════════════
    [RelayCommand]
    private async Task SavePdfAsync()
    {
        if (!HasStatement || string.IsNullOrEmpty(_loadedPartyId)) return;

        var defaultName = string.Join("_", new[]
        {
            ExportFileName.Sanitize(Statement.Party.Name),
            PartyStatementConstants.FileSlug,
            $"{_loadedFrom:yyyyMMdd}-{_loadedTo:yyyyMMdd}",
        }.Where(p => p.Length > 0)) + "." + PartyStatementConstants.PdfExtension;

        var path = DialogService.PickSaveFile(PdfDialogTitle, PartyStatementConstants.PdfFilter, defaultName);
        if (path == null) return;

        SetBusy(true, "Downloading PDF…");
        try
        {
            var bytes = await _statements.DownloadPdfAsync(_loadedPartyId, _loadedFrom, _loadedTo);
            if (bytes.Length == 0) throw new InvalidOperationException("The server returned an empty PDF.");
            await File.WriteAllBytesAsync(path, bytes);
            SetBusy(false);
            OpenFile(path);
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
    }

    private static void OpenFile(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch { DialogService.Info($"The statement was saved:\n\n{path}", "Saved"); }
    }

    // ═══════════════════════════════════════════════════════════
    // SEND WHATSAPP
    // ═══════════════════════════════════════════════════════════
    [RelayCommand]
    private Task SendWhatsAppAsync() => RunExclusiveAsync(SendWhatsAppCoreAsync);

    private async Task SendWhatsAppCoreAsync()
    {
        if (!HasStatement || string.IsNullOrEmpty(_loadedPartyId) || !CanSendWhatsApp) return;

        var party = Statement.Party;
        var target = string.IsNullOrWhiteSpace(party.Mobile) ? party.Name : $"{party.Name} ({party.Mobile})";
        if (!DialogService.Confirm(
                $"Send the statement for {PeriodText} to {target} on WhatsApp?", "Send on WhatsApp"))
            return;

        SetBusy(true, "Sending on WhatsApp…");
        try
        {
            var result = await _statements.SendWhatsAppAsync(_loadedPartyId, _loadedFrom, _loadedTo);
            SetBusy(false);
            ReportWhatsAppResult(result, party.Name);
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
    }

    // "skipped" arrives as a reason string (e.g. "no-mobile") or a boolean; false means not skipped.
    private static bool IsSkipped(PartyStatementWhatsAppResult r) =>
        r.Status == PartyStatementConstants.WhatsAppSkipped
        || (!string.IsNullOrWhiteSpace(r.Skipped) && !string.Equals(r.Skipped, "false", StringComparison.OrdinalIgnoreCase));

    private static void ReportWhatsAppResult(PartyStatementWhatsAppResult result, string partyName)
    {
        if (result.Sent || result.Status == PartyStatementConstants.WhatsAppSent)
        {
            DialogService.Info($"Statement sent to {partyName} on WhatsApp.", "WhatsApp");
        }
        else if (result.DryRun == true || result.Status == PartyStatementConstants.WhatsAppDryRun)
        {
            DialogService.Info("WhatsApp is not enabled on the server (dry run). Nothing was sent.", "WhatsApp");
        }
        else if (IsSkipped(result))
        {
            DialogService.Warning($"Not sent: {partyName} has no mobile number on file.", "WhatsApp");
        }
        else
        {
            var detail = string.IsNullOrWhiteSpace(result.Error) ? string.Empty : $"\n\n{result.Error}";
            DialogService.Error($"The statement could not be sent to {partyName}.{detail}", "WhatsApp");
        }
    }
}
