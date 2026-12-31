using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// What the two product-wise reports share: all products of the scope and period are loaded once, the search box
/// narrows them while typing (name, code or barcode), totals follow what is shown, and a row opens its details.
/// </summary>
public abstract partial class ProductReportViewModel<TRow> : ReportListViewModel where TRow : ProductReportRow
{
    private List<TRow> _all = new();
    // The filters of the rows on screen: details are asked for with the same ones.
    private ReportQuery? _shown;

    protected readonly IProductReportService Products;
    private readonly ISalesService _sales;
    private readonly IPurchaseService _purchases;

    public ObservableCollection<TRow> Rows { get; } = new();
    public ListLoadState State { get; }

    [ObservableProperty] private IReadOnlyList<StatTile> _tiles = Array.Empty<StatTile>();
    [ObservableProperty] private string _productsText = string.Empty;
    /// <summary>The total row is shown only under rows.</summary>
    [ObservableProperty] private bool _hasRows;

    public override bool SupportsScope => true;
    public override bool ShowTypeFilters => false;
    public override bool ShowStatusFilter => false;
    public override bool ShowSearch => true;
    public override string SearchCaption => "Name, code or barcode";

    /// <summary>Raised with a ready details window model; the view shows it.</summary>
    public event Action<ProductDetailViewModel>? DetailsRequested;

    protected ProductReportViewModel(
        IProductReportService products, ISalesService sales, IPurchaseService purchases,
        IFinancialYearService financialYearService, IStoreService storeService, IAuthService auth,
        IPermissionService permissions, ITabularExportService exporter)
        : base(financialYearService, storeService, auth, permissions, exporter)
    {
        Products = products;
        _sales = sales;
        _purchases = purchases;
        State = new ListLoadState(RefreshAsync);
    }

    /// <summary>Every product of the server query. <c>Apply</c> sets whatever else came with it.</summary>
    protected abstract Task<(List<TRow> Rows, Action Apply)> FetchRowsAsync(ReportQuery query);

    /// <summary>Tiles and total row of the rows shown.</summary>
    protected abstract void ShowFigures(IReadOnlyList<TRow> rows);

    protected abstract Task<ProductDetail> FetchDetailAsync(TRow row, ReportQuery query);
    protected abstract bool IsSalesReport { get; }

    // The search stays on this side: the server's matches names only.
    protected virtual ReportQuery ListQuery()
    {
        var query = BuildQuery();
        query.Search = null;
        return query;
    }

    protected override Task LoadAsync()
    {
        var query = ListQuery();
        return State.RunAsync(() => FetchRowsAsync(query), loaded =>
        {
            _shown = query;
            _all = WithShares(loaded.Rows);
            loaded.Apply();
            ApplySearch();
        }, Clear, () => Rows.Count == 0);
    }

    private void Clear()
    {
        _all = new List<TRow>();
        _shown = null;
        Rows.Clear();
        Tiles = Array.Empty<StatTile>();
        ProductsText = string.Empty;
        HasRows = false;
        TotalCount = 0;
    }

    private static List<TRow> WithShares(List<TRow> rows)
    {
        var total = rows.Sum(r => r.Amount);
        foreach (var row in rows)
            row.SharePct ??= total > 0 ? Math.Round(row.Amount / total * 100, 2) : 0;
        return rows;
    }

    private static IEnumerable<TRow> Filter(IEnumerable<TRow> rows, string? search) =>
        string.IsNullOrWhiteSpace(search) ? rows : rows.Where(r => r.Matches(search.Trim()));

    private void ApplySearch()
    {
        Rows.Clear();
        foreach (var row in Filter(_all, SearchText)) Rows.Add(row);
        TotalCount = Rows.Count;
        HasRows = Rows.Count > 0;
        TotalPages = 1;
        Page = 1;
        ProductsText = Rows.Count == _all.Count ? $"{Rows.Count:N0} products" : $"{Rows.Count:N0} of {_all.Count:N0}";
        ShowFigures(Rows);
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName != nameof(SearchText) || State.IsLoading || State.HasError || _shown == null) return;
        ApplySearch();
        State.IsEmpty = Rows.Count == 0;
    }

    [RelayCommand]
    private void ShowDetails(TRow? row)
    {
        if (row == null || _shown is not { } query) return;
        var period = $"{PeriodText}   ·   {ExportScope}";
        DetailsRequested?.Invoke(new ProductDetailViewModel(IsSalesReport, row.Name, period,
            () => FetchDetailAsync(row, query), _sales, _purchases));
    }

    protected override async Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct)
    {
        var search = query.Search;
        var server = query.Clone();
        server.Search = null;
        var (rows, _) = await FetchRowsAsync(server);
        var shown = Filter(WithShares(rows), search).Cast<object>().ToList();
        return new ExportPage(shown, shown.Count);
    }
}
