using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;

namespace POS.Client.ViewModels.Reports;

/// <summary>History tab: every receipt / payment against a credit, with the Cash &amp; Bank account and who took it.</summary>
public sealed partial class CreditStatementViewModel
{
    private static readonly FilterOption AllKinds = new("All types", string.Empty);
    private string? _accountFilter;

    public ObservableCollection<CreditHistoryRow> HistoryRows { get; } = new();
    public ObservableCollection<CreditAccountChip> AccountChips { get; } = new();
    public ObservableCollection<FilterOption> KindOptions { get; } = new();
    [ObservableProperty] private FilterOption? _selectedHistoryKind;
    [ObservableProperty] private CreditHistorySummary _historySummary = new();

    public ObservableCollection<FilterOption> AccountOptions { get; } = new();
    [ObservableProperty] private FilterOption? _selectedAccount;

    private static readonly FilterOption AllAccounts = new("All accounts", string.Empty);

    partial void OnSelectedAccountChanged(FilterOption? value)
    {
        if (!_ready || value == null) return;
        _accountFilter = string.IsNullOrEmpty(value.Value) ? null : value.Value;
        MarkChips();
        _ = ReloadFromFirstPageAsync();
    }

    /// <summary>Click an account to see only its money; click it again to see all accounts.</summary>
    [RelayCommand]
    private Task ToggleAccountAsync(CreditAccountChip? chip)
    {
        if (chip == null) return Task.CompletedTask;
        Silently(() => UseAccount(chip.IsActive ? null : chip.AccountId));
        MarkChips();
        return ReloadFromFirstPageAsync();
    }

    private void UseAccount(string? accountId)
    {
        _accountFilter = accountId;
        SelectedAccount = AccountOptions.FirstOrDefault(o => o.Value == accountId) ?? AllAccounts;
    }

    private void ResetAccountOptions()
    {
        AccountOptions.Clear();
        AccountOptions.Add(AllAccounts);
        SelectedAccount = AllAccounts;
    }

    /// <summary>Accounts seen in the replies stay pickable while one of them is being filtered on.</summary>
    private void RememberAccounts(IEnumerable<CreditAccountFlow> accounts)
    {
        foreach (var a in accounts)
            if (AccountOptions.All(o => o.Value != a.AccountId))
                AccountOptions.Add(new FilterOption(a.AccountName, a.AccountId));
    }

    private void RebuildKindOptions(IReadOnlyCollection<string> kinds)
    {
        var wanted = CreditStatementConstants.AccountKinds.Where(kinds.Contains).ToList();
        if (KindOptions.Skip(1).Select(o => o.Value).SequenceEqual(wanted)) return;

        var selected = SelectedHistoryKind?.Value;
        var ready = _ready;
        _ready = false;
        KindOptions.Clear();
        KindOptions.Add(AllKinds);
        foreach (var kind in wanted)
            KindOptions.Add(new FilterOption(CreditStatementActions.TypeLabel(kind, Permissions), kind));
        SelectedHistoryKind = KindOptions.FirstOrDefault(o => o.Value == selected) ?? AllKinds;
        _ready = ready;
    }

    private CreditHistoryQuery HistoryQuery(ReportQuery query) => new()
    {
        Scope = query.Scope,
        StoreId = query.StoreId,
        Kind = string.IsNullOrEmpty(SelectedHistoryKind?.Value) ? null : SelectedHistoryKind!.Value,
        Flow = SelectedFlow.Value,
        Method = SelectedMethod.Value,
        AccountId = _accountFilter,
        DateFrom = DateFrom,
        DateTo = DateTo,
        Search = query.Search,
        Page = query.Page,
        Limit = query.PageSize,
    };

    private async Task LoadHistoryAsync()
    {
        var version = ++_loadVersion;
        ListState.Start();
        if (DateFrom.Date > DateTo.Date)
        {
            ShowHistory(new CreditHistoryResult());
            ListState.Failed(CreditStatementConstants.RangeOrderMessage);
            return;
        }

        CreditHistoryResult result;
        try
        {
            result = await _service.GetHistoryAsync(HistoryQuery(BuildQuery()));
        }
        catch (Exception ex)
        {
            if (version != _loadVersion) return;
            ShowHistory(new CreditHistoryResult());
            ListState.Failed(ex.Message);
            return;
        }
        if (version != _loadVersion) return;

        ShowHistory(result);
        ListState.Loaded(HistoryRows.Count, CreditStatementConstants.NoHistoryEmpty);
    }

    private void ShowHistory(CreditHistoryResult result)
    {
        HistoryRows.Clear();
        foreach (var row in result.Rows)
        {
            row.TypeLabel = CreditStatementActions.TypeLabel(row.Kind, Permissions);
            HistoryRows.Add(row);
        }
        AccountChips.Clear();
        FooterText = $"On this page:  Money in Rs. {HistoryRows.Where(r => !r.IsOut).Sum(r => r.Amount):N2}"
                     + $"   |   Money out Rs. {HistoryRows.Where(r => r.IsOut).Sum(r => r.Amount):N2}";
        // A store user's payments go to head-office accounts, which are not named to them.
        var named = result.Summary.ByAccount.Where(a => !string.IsNullOrWhiteSpace(a.AccountName)).ToList();
        Silently(() => RememberAccounts(named));
        foreach (var a in named)
            AccountChips.Add(new CreditAccountChip(a.AccountId, a.AccountName, a.MoneyIn, a.MoneyOut, a.AccountId == _accountFilter));
        HistorySummary = result.Summary;
        TotalCount = result.Total;
        TotalPages = Math.Max(1, result.TotalPages);
        Page = result.Page <= 0 ? Page : result.Page;
    }
}
