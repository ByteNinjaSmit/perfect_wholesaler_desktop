using System.Windows;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Cash;

/// <summary>Read-only account statement with running balance + pagination.</summary>
public partial class StatementWindow : Window
{
    private readonly ICashBankService _cashBank;
    private readonly Account _account;
    private const int PageSize = 50;
    private int _page = 1;
    private int _totalPages = 1;

    public StatementWindow(ICashBankService cashBank, Account account)
    {
        InitializeComponent();
        _cashBank = cashBank;
        _account = account;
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
}
