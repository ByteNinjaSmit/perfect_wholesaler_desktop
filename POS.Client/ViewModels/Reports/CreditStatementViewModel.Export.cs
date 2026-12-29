using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Export;

namespace POS.Client.ViewModels.Reports;

/// <summary>Excel / PDF of what the screen shows: the accounts of the tab, or the History list.</summary>
public sealed partial class CreditStatementViewModel
{
    private static readonly IReadOnlyList<ExportColumn> AccountColumns = ExportColumnBuilder.For<CreditStatementRow>()
        .Text("Name", r => r.Name)
        .Text("Type", r => r.TypeLabel)
        .Text("Store", r => r.StoreText)
        .Text("Mobile", r => r.Mobile)
        .Text("Note", r => r.Note)
        .Currency("Total", r => r.Total)
        .Currency("Settled", r => r.Settled)
        .Currency("To Receive", r => r.IsReceivable ? r.Outstanding : 0m, ExportTotal.Sum)
        .Currency("To Pay", r => r.IsPayable ? r.Outstanding : 0m, ExportTotal.Sum)
        .Integer("Items", r => r.OpenItems)
        .Date("Oldest", r => r.OldestDate)
        .Integer("Age (days)", r => r.AgeDays)
        .Date("Last Payment", r => r.LastPaymentDate)
        .Build();

    private static readonly IReadOnlyList<ExportColumn> HistoryColumns = ExportColumnBuilder.For<CreditHistoryRow>()
        .DateTime("Date", r => r.Date)
        .Text("Type", r => r.TypeLabel)
        .Text("Name", r => r.Name)
        .Text("Ref No", r => r.RefNo)
        .Text("Particulars", r => r.Description)
        .Text("Method", r => r.MethodText)
        .Text("Account", r => r.AccountName)
        .Currency("Money In", r => r.IsOut ? 0m : r.Amount, ExportTotal.Sum)
        .Currency("Money Out", r => r.IsOut ? r.Amount : 0m, ExportTotal.Sum)
        .Text("By", r => r.ReceivedBy)
        .Build();

    private ReportQuery? _exportSnapshot;

    public override bool CanExport
    {
        get
        {
            if (SelectedTab == null || IsStatsTab) return false;
            var kinds = CreditStatementConstants.AccountKinds.Contains(SelectedTab.Kind)
                ? new[] { SelectedTab.Kind }
                : Tabs.Where(t => t.IsVisible && CreditStatementConstants.AccountKinds.Contains(t.Kind)).Select(t => t.Kind).ToArray();
            // A combined list is exportable only when every section in it is.
            return kinds.Length > 0 && kinds.All(k => CreditStatementActions.CanExportSection(k, Permissions));
        }
    }

    public override string ExportTitle => $"{CreditStatementConstants.Title} - {SelectedTab.Label}";
    public override IReadOnlyList<ExportColumn> ExportColumns => IsHistoryTab ? HistoryColumns : AccountColumns;
    public override (DateTime From, DateTime To)? ExportPeriod => IsHistoryTab ? (DateFrom, DateTo) : null;

    public override void BeginExport() => _exportSnapshot = BuildQuery();

    public override IReadOnlyList<(string, string)> ExportFilterSummary()
    {
        var items = new List<(string, string)>();
        if (IsHistoryTab)
        {
            items.Add(("Period", PeriodText));
            if (!string.IsNullOrEmpty(SelectedHistoryKind?.Value)) items.Add(("Section", SelectedHistoryKind!.Label));
            if (SelectedFlow.Value != CreditStatementConstants.FlowAll) items.Add(("Money", SelectedFlow.Label));
            if (SelectedMethod.Value != CreditStatementFilters.MethodAll) items.Add(("Method", SelectedMethod.Label));
            if (_accountFilter != null && SelectedAccount != null) items.Add(("Account", SelectedAccount.Label));
        }
        else
        {
            items.Add(("Show", DirectionChips.First(c => c.IsActive).Label));
            var quick = QuickChips.FirstOrDefault(c => c.IsActive);
            if (quick != null) items.Add(("Quick filter", quick.Label));
            else if (_status == CreditStatementConstants.StatusSettled) items.Add(("Status", "Settled"));
            if (SelectedAge.Value != CreditStatementFilters.AgeAll) items.Add(("Age", SelectedAge.Label));
            if (!string.IsNullOrWhiteSpace(MinAmountText)) items.Add(("Minimum amount", MinAmountText.Trim()));
            if (!string.IsNullOrWhiteSpace(MaxAmountText)) items.Add(("Maximum amount", MaxAmountText.Trim()));
            if (!string.IsNullOrWhiteSpace(IdleDaysText)) items.Add(("No payment for (days)", IdleDaysText.Trim()));
            items.Add(("Sort", SelectedSort.Label));
        }
        items.Add(("Scope", ExportScope ?? string.Empty));
        if (!string.IsNullOrWhiteSpace(SearchText)) items.Add(("Search", SearchText.Trim()));
        return items;
    }

    public override IReadOnlyList<ExportSection> ExportSections() => IsHistoryTab
        ? AccountChips.Count == 0 ? Array.Empty<ExportSection>() : new[]
        {
            new ExportSection("Money by account", AccountChips.Select(a =>
                (a.Name, $"In {ExportFormatting.FormatInr(a.MoneyIn)}, Out {ExportFormatting.FormatInr(a.MoneyOut)}")).ToList()),
        }
        : new[]
        {
            new ExportSection("Outstanding", new[]
            {
                ("To Receive", ExportFormatting.FormatInr(Summary.ToReceive)),
                ("To Pay", ExportFormatting.FormatInr(Summary.ToPay)),
                ("Net", ExportFormatting.FormatInr(Summary.Net)),
            }),
        };

    protected override async Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct)
    {
        // Search / scope as they were when the export started; only the page moves.
        var frozen = (_exportSnapshot ?? query).Clone();
        frozen.Page = query.Page;
        frozen.PageSize = query.PageSize;

        if (IsHistoryTab)
        {
            var history = await _service.GetHistoryAsync(HistoryQuery(frozen));
            foreach (var row in history.Rows) row.TypeLabel = CreditStatementActions.TypeLabel(row.Kind, Permissions);
            return new ExportPage(history.Rows.Cast<object>().ToList(), history.Total);
        }
        var accounts = await _service.GetAsync(AccountsQuery(frozen));
        foreach (var row in accounts.Rows) row.TypeLabel = CreditStatementActions.TypeLabel(row.Kind, Permissions);
        return new ExportPage(accounts.Rows.Cast<object>().ToList(), accounts.Total);
    }
}
