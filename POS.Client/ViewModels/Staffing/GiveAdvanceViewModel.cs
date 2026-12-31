using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Staffing;

/// <summary>The Give Advance window of one staff member: amount, account, dates, reason.</summary>
public partial class GiveAdvanceViewModel : BaseViewModel
{
    private readonly ICashAdvanceService _advances;
    private readonly ICashBankService _cashBank;
    private readonly IPermissionService _permissions;
    private readonly decimal _owed;

    /// <summary>Raised once the server has recorded the advance.</summary>
    public event Action? Saved;

    public GiveAdvanceViewModel(Staff staff, ICashAdvanceService advances, ICashBankService cashBank,
        IPermissionService permissions, decimal advanceOwed = 0, Func<DateTime>? today = null)
    {
        Staff = staff;
        _advances = advances;
        _cashBank = cashBank;
        _permissions = permissions;
        _owed = advanceOwed;
        _issueDate = (today ?? (() => IstDateTime.Today))().Date;
    }

    public Staff Staff { get; }
    public string StaffTitle => Staff.StaffCode.Length > 0 ? $"{Staff.Name} ({Staff.StaffCode})" : Staff.Name;
    public string OwedText => _owed > 0 ? $"Advance already with them: {ExportFormatting.FormatInr(_owed)}" : string.Empty;
    public bool CanGive => _permissions.CanCreate(AppModules.CashAdvances);
    public bool IsSaved { get; private set; }

    public ObservableCollection<Account> Accounts { get; } = new();

    [ObservableProperty] private string _amountText = string.Empty;
    [ObservableProperty] private Account? _selectedAccount;
    [ObservableProperty] private DateTime _issueDate;
    [ObservableProperty] private DateTime? _dueDate;
    [ObservableProperty] private string _reason = string.Empty;
    [ObservableProperty] private string _formMessage = string.Empty;

    public async Task LoadAccountsAsync()
    {
        try
        {
            var all = await _cashBank.GetAccountsAsync();
            Accounts.Clear();
            foreach (var account in AdvanceRules.PayAccounts(all, Staff.StoreRef?.Id)) Accounts.Add(account);
            SelectedAccount = Accounts.FirstOrDefault();
            if (Accounts.Count == 0) FormMessage = "There is no cash or bank account to pay from.";
        }
        catch (Exception ex) { FormMessage = ex.Message; }
    }

    private string? Validate(out decimal amount)
    {
        if (!MoneyText.TryRead(AmountText, out amount)) return "Enter the amount in rupees, up to 2 decimals.";
        if (!CanGive) return "You don't have permission to issue advances.";
        return AdvanceRules.Problem(SelectedAccount, amount);
    }

    /// <summary>Exclusive: a second press while the first is saving cannot pay the advance twice.</summary>
    [RelayCommand]
    private Task SaveAsync() => RunExclusiveAsync(async () =>
    {
        if (IsSaved) return;
        FormMessage = Validate(out var amount) ?? string.Empty;
        if (FormMessage.Length > 0) return;

        SetBusy(true, "Giving advance…");
        try
        {
            var result = await _advances.CreateAsync(AdvanceRules.Request(AdvanceRules.StaffBorrower, Staff.Id,
                StaffTitle, Staff.StoreRef?.Id, SelectedAccount!, amount, IssueDate, DueDate, Reason, notes: null,
                _permissions.IsCentralUser));
            if (!result.Success)
            {
                FormMessage = result.Message.Length > 0 ? result.Message : "Failed to issue advance.";
                return;
            }
            IsSaved = true;
            Saved?.Invoke();
        }
        catch (Exception ex) { FormMessage = ex.Message; }
        finally { SetBusy(false, string.Empty); }
    });
}
