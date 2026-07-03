using System;
using System.Windows;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Expenses;

/// <summary>Book a single expense occurrence against an account.</summary>
public partial class ExpenseEntryWindow : Window
{
    private readonly IExpenseService _expenses;
    private readonly ExpenseAccount _account;

    public ExpenseEntryWindow(IExpenseService expenses, ExpenseAccount account)
    {
        InitializeComponent();
        _expenses = expenses;
        _account = account;
        AccountName.Text = $"{account.Name}  •  {account.Category}";
        CategoryCombo.ItemsSource = ExpenseEnums.CommonCategories;
        CategoryCombo.Text = account.Category;
        DatePick.SelectedDate = DateTime.Today;
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (DatePick.SelectedDate == null)
        {
            DialogService.Warning("Please choose a date.", "Expense Entry");
            return;
        }
        if (!decimal.TryParse(AmountBox.Text, out var amount) || amount <= 0)
        {
            DialogService.Warning("Enter a valid amount greater than zero.", "Expense Entry");
            return;
        }

        SaveBtn.IsEnabled = false;
        try
        {
            var req = new CreateExpenseEntryRequest
            {
                Amount = amount,
                Date = DatePick.SelectedDate.Value.ToString("yyyy-MM-dd"),
                Category = string.IsNullOrWhiteSpace(CategoryCombo.Text) ? null : CategoryCombo.Text.Trim(),
                Description = string.IsNullOrWhiteSpace(DescBox.Text) ? null : DescBox.Text.Trim(),
            };
            await _expenses.CreateEntryAsync(_account.Id, req);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "Expense Entry");
            SaveBtn.IsEnabled = true;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
