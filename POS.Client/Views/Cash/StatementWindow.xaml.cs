using System.Windows;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;

namespace POS.Client.Views.Cash;

/// <summary>Read-only account statement with running balance + pagination.</summary>
public partial class StatementWindow : Window, IExportableList
{
    private readonly ICashBankService _cashBank;
    private readonly Account _account;
    private readonly ITabularExportService _exporter;
    private readonly IPermissionService _permissions;
    private const int PageSize = 50;
    private int _page = 1;
    private int _totalPages = 1;

    public StatementWindow(ICashBankService cashBank, Account account, ITabularExportService exporter, IPermissionService permissions)
    {
        InitializeComponent();
        DataContext = this;
        _cashBank = cashBank;
        _account = account;
        _exporter = exporter;
        _permissions = permissions;
        AccountName.Text = account.Name;
        AccountBalance.Text = $"{account.TypeLabel}  •  Current Balance ₹ {account.CurrentBalance:N2}";
        Loaded += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            var result = await _cashBank.GetStatementAsync(_account.Id, page: _page, limit: PageSize);
            if (result == null) return;

            Grid.ItemsSource = result.Data;
            TotalReceived.Text = $"₹ {result.Totals.TotalReceived:N2}";
            TotalPaid.Text = $"₹ {result.Totals.TotalPaid:N2}";
            _totalPages = System.Math.Max(1, result.TotalPages);
            _page = result.Page;
            PageInfo.Text = $"Page {_page} of {_totalPages}  •  {result.Total} entries";
            PrevBtn.IsEnabled = result.HasPrev;
            NextBtn.IsEnabled = result.HasNext;
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "Statement");
        }
    }

    private async void Prev_Click(object sender, RoutedEventArgs e)
    {
        if (_page <= 1) return;
        _page--;
        await LoadAsync();
    }

    private async void Next_Click(object sender, RoutedEventArgs e)
    {
        if (_page >= _totalPages) return;
        _page++;
        await LoadAsync();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    // ── Export (Excel / PDF) ───────────────────────────────────────────
    public bool CanExport => _permissions.CanExport(AppModules.CashBank);

    public string ExportTitle => $"Statement - {_account.Name}";

    public IReadOnlyList<ExportColumn> ExportColumns { get; } = ExportColumnBuilder.For<AccountTransaction>()
        .Text("Date", t => t.DateDisplay)
        .Text("Type", t => t.TypeDisplay)
        .Text("Ref", t => t.TxnNo)
        .Text("Party", t => t.Party)
        .Text("Mode", t => t.Mode)
        .Currency("Received", t => t.Received, ExportTotal.Sum)
        .Currency("Paid", t => t.Paid, ExportTotal.Sum)
        .Currency("Balance", t => t.BalanceAfter)
        .Text("Note", t => t.Note)
        .Build();

    public IReadOnlyList<(string, string)> ExportFilterSummary() =>
        new[] { ("Account", _account.Name), ("Type", _account.TypeLabel), ("Current Balance", $"₹ {_account.CurrentBalance:N2}") };

    public async Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        var result = await _cashBank.GetStatementAsync(_account.Id, page: page, limit: pageSize);
        if (result == null) return new ExportPage(Array.Empty<object>(), 0);
        return new ExportPage(result.Data.Cast<object>().ToList(), result.Total);
    }

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
