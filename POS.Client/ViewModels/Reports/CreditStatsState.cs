using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>Receive / pay of one section or age band; the shares (0..1 of the largest figure) size the bars.</summary>
public sealed record CreditBarRow(
    string Label, decimal Receivable, decimal Payable, double ReceivableShare, double PayableShare, int Accounts = 0);

/// <summary>Money in / out of one month, with bar shares (0..1 of the largest month).</summary>
public sealed record CreditMonthBar(string Label, decimal MoneyIn, decimal MoneyOut, double InShare, double OutShare);

/// <summary>The Stats tab: GET /stats for the picked scope, shaped into bars and lists.</summary>
public sealed partial class CreditStatsState : ObservableObject
{
    private const string MonthFormat = "yyyy-MM";
    private const string MonthLabelFormat = "MMM yyyy";

    private readonly ICreditStatementService _service;
    private readonly Func<string, string> _typeLabel;
    private int _version;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NetAmount), nameof(NetCaption), nameof(NetIsPayable),
        nameof(OldestReceivableText), nameof(OldestPayableText))]
    private CreditStats _data = new();

    [ObservableProperty] private IReadOnlyList<CreditBarRow> _sections = Array.Empty<CreditBarRow>();
    [ObservableProperty] private IReadOnlyList<CreditBarRow> _ageBands = Array.Empty<CreditBarRow>();
    [ObservableProperty] private IReadOnlyList<CreditMonthBar> _months = Array.Empty<CreditMonthBar>();
    [ObservableProperty] private bool _hasData;

    public CreditListState ListState { get; }

    public decimal NetAmount => Math.Abs(Data.Net);
    public bool NetIsPayable => Data.Net < 0m;
    public string NetCaption => NetIsPayable ? "Net: you will pay" : "Net: you will get";
    public string OldestReceivableText => Oldest(Data.ReceivableAccounts, Data.OldestReceivableDays);
    public string OldestPayableText => Oldest(Data.PayableAccounts, Data.OldestPayableDays);

    public CreditStatsState(ICreditStatementService service, Func<string, string> typeLabel, CreditListState listState)
    {
        _service = service;
        _typeLabel = typeLabel;
        ListState = listState;
    }

    /// <summary>Loads the figures; returns them, or null when the reply failed or a newer load replaced it.</summary>
    public async Task<CreditStats?> LoadAsync(CreditStatsQuery query)
    {
        var version = ++_version;
        ListState.Start();
        CreditStats stats;
        try
        {
            stats = await _service.GetStatsAsync(query);
        }
        catch (Exception ex)
        {
            if (version != _version) return null;
            HasData = false;
            ListState.Failed(ex.Message);
            return null;
        }
        if (version != _version) return null;

        Show(stats);
        ListState.Loaded(1, string.Empty);
        return stats;
    }

    private void Show(CreditStats stats)
    {
        foreach (var account in stats.TopReceivable.Concat(stats.TopPayable))
            account.TypeLabel = _typeLabel(account.Kind);
        Data = stats;

        var sectionMax = stats.ByKind.SelectMany(k => new[] { k.Receivable, k.Payable }).DefaultIfEmpty().Max();
        Sections = stats.ByKind.Select(k => new CreditBarRow(
            _typeLabel(k.Kind), k.Receivable, k.Payable, Share(k.Receivable, sectionMax), Share(k.Payable, sectionMax), k.Accounts)).ToList();

        var r = stats.Ageing.Receivable;
        var p = stats.Ageing.Payable;
        var bands = new (string Label, decimal In, decimal Out)[]
        {
            ("0 - 30 days", r.D30, p.D30), ("31 - 60 days", r.D60, p.D60),
            ("61 - 90 days", r.D90, p.D90), ("Over 90 days", r.Over90, p.Over90),
        };
        var bandMax = bands.Max(b => Math.Max(b.In, b.Out));
        AgeBands = bands.Select(b => new CreditBarRow(b.Label, b.In, b.Out, Share(b.In, bandMax), Share(b.Out, bandMax))).ToList();

        var monthMax = stats.Monthly.SelectMany(m => new[] { m.MoneyIn, m.MoneyOut }).DefaultIfEmpty().Max();
        Months = stats.Monthly.Select(m => new CreditMonthBar(
            MonthLabel(m.Month), m.MoneyIn, m.MoneyOut, Share(m.MoneyIn, monthMax), Share(m.MoneyOut, monthMax))).ToList();
        HasData = true;
    }

    private static double Share(decimal value, decimal max) => max <= 0m ? 0d : (double)(Math.Max(0m, value) / max);

    private static string MonthLabel(string month) =>
        DateTime.TryParseExact(month, MonthFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? day.ToString(MonthLabelFormat, CultureInfo.InvariantCulture)
            : month;

    private static string Oldest(int accounts, int? days)
    {
        var count = accounts == 1 ? "1 account" : $"{accounts} accounts";
        return days is { } d ? $"{count}, oldest {d} days" : count;
    }
}
