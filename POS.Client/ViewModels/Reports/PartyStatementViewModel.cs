using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Reports ▸ Party Statement: the accounts on the left (<see cref="PartyAccountsState"/>), the opened party's
/// detailed ledger on the right. This file holds which account is open; the ledger, the actions and the output
/// (print / PDF / Excel / WhatsApp) are in the other parts.
/// Suppliers only for users who may see them; settle, WhatsApp and reminder need Parties UPDATE.
/// </summary>
public partial class PartyStatementViewModel : BaseViewModel, IExportableList
{
    private readonly IPartyLedgerService _ledgers;
    private readonly IPartyStatementService _statements;
    private readonly IPaymentReminderService _reminders;
    private readonly IPermissionService _permissions;
    private readonly IAuthService _auth;
    private readonly ICashBankService _cashBank;
    private readonly INavigationService _navigation;
    private readonly ITabularExportService _exporter;
    private readonly LedgerBillLoader _bills;

    private PartyAccountRow? _preselect;

    public PartyAccountsState Accounts { get; }

    /// <summary>Customers / Suppliers switch; only one entry (and no switch) without supplier access.</summary>
    public IReadOnlyList<CreditChip> KindChips { get; }
    public bool ShowKindSwitch => KindChips.Count > 1;

    [ObservableProperty] private PartyAccountRow? _account;
    public bool HasAccount => Account != null;
    public bool IsSupplier => Account?.IsSupplier ?? Accounts.Kind == PartyStatementConstants.KindSupplier;

    /// <summary>Customer payment reminders list (the whole list window).</summary>
    public bool CanOpenReminderList => _permissions.CanRead(AppModules.Parties);

    private bool CanManage => _permissions.CanUpdate(AppModules.Parties);

    public PartyStatementViewModel(
        IPartyLedgerService ledgers,
        IPartyStatementService statements,
        IPaymentReminderService reminders,
        IPermissionService permissions,
        IAuthService auth,
        ICashBankService cashBank,
        INavigationService navigation,
        ITabularExportService exporter,
        LedgerBillLoader bills)
    {
        _ledgers = ledgers;
        _statements = statements;
        _reminders = reminders;
        _permissions = permissions;
        _auth = auth;
        _cashBank = cashBank;
        _navigation = navigation;
        _exporter = exporter;
        _bills = bills;

        var kinds = new List<CreditChip> { new("Customers", PartyStatementConstants.KindCustomer) };
        if (permissions?.CanSeeSuppliers == true) kinds.Add(new("Suppliers", PartyStatementConstants.KindSupplier));
        kinds[0].IsActive = true;
        KindChips = kinds;

        Accounts = new PartyAccountsState(ledgers);
        Accounts.Chosen += row =>
        {
            if (row.PartyId != Account?.PartyId) _ = OpenAsync(row);
        };
        InitLedger();
    }

    /// <summary>
    /// Deep link (header search, Credit Statement): the next <see cref="InitAsync"/> opens this customer
    /// (a SaleCustomer id), even if it is not on the first page of the list.
    /// </summary>
    public void PreselectCustomer(string customerId, string name, string mobile) =>
        Preselect(PartyStatementConstants.KindCustomer, customerId, name, mobile);

    /// <summary>Deep link from Purchase Report ▸ Supplier Accounts ▸ View, optionally for that report's period.</summary>
    public void PreselectSupplier(string supplierId, string name, string mobile, DateTime? from = null, DateTime? to = null)
    {
        if (!_permissions.CanSeeSuppliers) return;
        Preselect(PartyStatementConstants.KindSupplier, supplierId, name, mobile);
        if (from.HasValue || to.HasValue) SetDates(from ?? DateFrom, to ?? DateTo);
    }

    private void Preselect(string kind, string partyId, string name, string mobile)
    {
        if (string.IsNullOrWhiteSpace(partyId)) return;
        _preselect = new PartyAccountRow { PartyId = partyId, Name = name, Mobile = mobile, Type = kind };
        ShowKind(kind);
    }

    private void ShowKind(string kind)
    {
        foreach (var chip in KindChips) chip.IsActive = chip.Value == kind;
        CloseAccount();
        Accounts.Reset(kind);
    }

    /// <summary>First load: all accounts, then the deep-linked one or the first. Nobody has to press Load.</summary>
    [RelayCommand]
    public async Task InitAsync()
    {
        RefreshPeriodDates();
        var wanted = _preselect;
        _preselect = null;

        await Accounts.LoadAsync();
        if (wanted != null) await OpenAsync(Accounts.Include(wanted));
        else if (Account != null) await RefreshLedgerAndRow();
        else await OpenFirstAsync();
    }

    [RelayCommand]
    private async Task SelectKindAsync(CreditChip? chip)
    {
        if (chip == null || chip.IsActive) return;
        ShowKind(chip.Value);
        await Accounts.LoadAsync();
        await OpenFirstAsync();
    }

    private Task OpenFirstAsync() =>
        Account == null && Accounts.Rows.Count > 0 ? OpenAsync(Accounts.Rows[0]) : Task.CompletedTask;

    private Task OpenAsync(PartyAccountRow row)
    {
        Account = row;
        Accounts.OpenPartyId = row.PartyId;
        Accounts.ShowOpen();
        return LoadLedgerAsync();
    }

    private void CloseAccount()
    {
        Account = null;
        ClearLedger();
    }

    /// <summary>F5, and after money moved: the list and the open ledger.</summary>
    [RelayCommand]
    public async Task RefreshAsync()
    {
        RefreshPeriodDates();
        await Accounts.LoadAsync();
        if (Account == null) await OpenFirstAsync();
        else await RefreshLedgerAndRow();
    }

    private Task RefreshLedgerAndRow()
    {
        var fresh = Accounts.Rows.FirstOrDefault(r => r.PartyId == Account!.PartyId);
        if (fresh != null) Account = fresh;
        return LoadLedgerAsync();
    }

    partial void OnAccountChanged(PartyAccountRow? value) => RaiseView();
}
