using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

/// <summary>
/// The Give Bonus form: one staff member, date, amount, reason and one settlement method.
/// Money leaves the chosen account(s); goods are a sale invoice already billed to the staff member.
/// </summary>
public partial class GiveBonusViewModel : BaseViewModel
{
    private readonly IStaffBonusService _bonuses;
    private readonly ICashBankService _cashBank;

    /// <summary>Raised once the server has recorded the bonus.</summary>
    public event Action? Saved;

    public bool IsSaved { get; private set; }

    public IReadOnlyList<BonusStaffOption> StaffOptions { get; }

    [ObservableProperty] private BonusStaffOption? _selectedStaff;
    [ObservableProperty] private DateTime _date = DateTime.Today;
    [ObservableProperty] private decimal _amount;
    [ObservableProperty] private string _note = string.Empty;
    [ObservableProperty] private bool _isGoods;
    [ObservableProperty] private string _invoiceNo = string.Empty;
    [ObservableProperty] private BonusInvoicePreview? _invoice;
    [ObservableProperty] private string _formMessage = string.Empty;

    public DateTime Today => DateTime.Today;
    public bool IsCashBank { get => !IsGoods; set => IsGoods = !value; }

    /// <summary>Accounts that may pay this staff member (their store's and head-office ones).</summary>
    public ObservableCollection<Account> Accounts { get; } = new();
    public ObservableCollection<SettlementLeg> Legs { get; } = new();

    public decimal TotalEntered => decimal.Round(Legs.Sum(l => l.Amount), 2);
    public string AllocationText => TotalEntered == Amount
        ? $"{ExportFormatting.FormatInr(TotalEntered)} allocated"
        : $"{ExportFormatting.FormatInr(TotalEntered)} allocated, {ExportFormatting.FormatInr(Amount - TotalEntered)} remaining";

    public GiveBonusViewModel(IStaffBonusService bonuses, ICashBankService cashBank,
        IReadOnlyList<BonusStaffOption> staff, string? staffId = null)
    {
        _bonuses = bonuses;
        _cashBank = cashBank;
        StaffOptions = staff;
        Legs.CollectionChanged += (_, _) => NotifyAllocation();
        _selectedStaff = staff.FirstOrDefault(s => s.Id == staffId);
    }

    /// <summary>Loads the accounts of the selected staff member and seeds one leg.</summary>
    public async Task LoadAccountsAsync()
    {
        Accounts.Clear();
        Legs.Clear();
        if (SelectedStaff is not { } staff) return;
        var accounts = await _cashBank.GetAccountsAsync(staff.StoreId);
        if (!ReferenceEquals(staff, SelectedStaff)) return; // another staff member was picked meanwhile

        Accounts.Clear();
        foreach (var account in accounts.Where(a => a.IsActive
                     && (a.ScopeStoreId.Length == 0 || a.ScopeStoreId == staff.StoreId)))
            Accounts.Add(account);

        Legs.Clear();
        var (lastCashId, _) = DepositAccountPreferenceStore.Get(staff.StoreId);
        var cash = Accounts.Where(a => a.IsCash).ToList();
        AddLeg(DepositAccountSelector.Pick(cash, lastCashId, staff.StoreId) ?? Accounts.FirstOrDefault(), Amount);
    }

    partial void OnSelectedStaffChanged(BonusStaffOption? value)
    {
        Invoice = null;
        _ = LoadAccountsAsync();
    }

    partial void OnIsGoodsChanged(bool value)
    {
        FormMessage = string.Empty;
        OnPropertyChanged(nameof(IsCashBank));
    }

    partial void OnInvoiceNoChanged(string value) => Invoice = null;

    partial void OnAmountChanged(decimal value)
    {
        // With one account the whole bonus comes from it; a split is typed by hand.
        if (Legs.Count == 1) Legs[0].Amount = value;
        NotifyAllocation();
    }

    private void AddLeg(Account? account, decimal amount)
    {
        var leg = new SettlementLeg { Account = account, Amount = decimal.Round(Math.Max(0, amount), 2) };
        leg.PropertyChanged += OnLegChanged;
        Legs.Add(leg);
    }

    private void OnLegChanged(object? sender, PropertyChangedEventArgs e) => NotifyAllocation();

    private void NotifyAllocation()
    {
        OnPropertyChanged(nameof(TotalEntered));
        OnPropertyChanged(nameof(AllocationText));
    }

    [RelayCommand]
    private void AddLeg()
    {
        if (Legs.Count >= StaffBonusConstants.MaxLegs) return;
        var used = Legs.Select(l => l.Account?.Id).ToHashSet();
        AddLeg(Accounts.FirstOrDefault(a => !used.Contains(a.Id)) ?? Accounts.FirstOrDefault(), Amount - TotalEntered);
    }

    [RelayCommand]
    private void RemoveLeg(SettlementLeg? leg)
    {
        if (leg == null || Legs.Count <= 1) return;
        leg.PropertyChanged -= OnLegChanged;
        Legs.Remove(leg);
    }

    [RelayCommand]
    private Task CheckInvoiceAsync() => RunExclusiveAsync(async () =>
    {
        FormMessage = string.Empty;
        Invoice = null;
        var no = InvoiceNo.Trim();
        if (SelectedStaff == null || no.Length == 0)
        {
            FormMessage = "Choose the staff member and enter the invoice number.";
            return;
        }
        try
        {
            Invoice = await _bonuses.PreviewInvoiceAsync(SelectedStaff.Id, no);
            if (Invoice != null && Amount <= 0) Amount = Invoice.Available;
        }
        catch (Exception ex) { FormMessage = ex.Message; }
    });

    private string? Validate()
    {
        if (SelectedStaff == null) return "Choose the staff member.";
        if (Date.Date > DateTime.Today) return "Bonus date cannot be in the future.";
        if (Amount <= 0) return "Enter the bonus amount.";
        if (Note.Trim().Length < 2) return "Enter the reason for the bonus.";
        if (IsGoods) return InvoiceNo.Trim().Length == 0 ? "Enter the sale invoice number of the goods." : null;
        if (Legs.Count == 0 || Legs.Any(l => l.Account == null)) return "Choose the account the bonus is paid from.";
        if (Legs.Any(l => l.Amount <= 0)) return "Each account amount must be greater than zero.";
        return TotalEntered == decimal.Round(Amount, 2)
            ? null
            : "The account amounts must add up to the bonus amount.";
    }

    /// <summary>Exclusive: a second click while the first is saving cannot pay the bonus twice.</summary>
    [RelayCommand]
    private Task SaveAsync() => RunExclusiveAsync(async () =>
    {
        if (IsSaved) return;
        FormMessage = Validate() ?? string.Empty;
        if (FormMessage.Length > 0) return;

        SetBusy(true, "Saving bonus…");
        try
        {
            var result = await _bonuses.GiveAsync(new GiveStaffBonusRequest
            {
                StaffId = SelectedStaff!.Id,
                Date = Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Amount = decimal.Round(Amount, 2),
                Note = Note.Trim(),
                Method = IsGoods ? StaffBonusConstants.MethodGoods : StaffBonusConstants.MethodCashBank,
                Legs = IsGoods
                    ? null
                    : Legs.Select(l => new StaffBonusLegRequest
                        { AccountId = l.Account!.Id, Amount = decimal.Round(l.Amount, 2) }).ToList(),
                SaleInvoiceNo = IsGoods ? InvoiceNo.Trim() : null,
            });
            if (!result.Success) { FormMessage = result.Message; return; }
            IsSaved = true;
            Saved?.Invoke();
        }
        catch (Exception ex) { FormMessage = ex.Message; }
        finally { SetBusy(false, string.Empty); }
    });
}
