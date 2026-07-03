using System.Collections.Generic;
using System.Linq;
using System.Windows;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Expenses;

/// <summary>Add / edit an expense (payable) account. Scope is fixed once created.</summary>
public partial class ExpenseAccountWindow : Window
{
    private readonly IExpenseService _expenses;
    private readonly IStoreService _storeService;
    private readonly bool _isSuperAdmin;
    private readonly string? _scopedStoreId;
    private readonly ExpenseAccount? _existing;

    public ExpenseAccountWindow(
        IExpenseService expenses,
        IStoreService storeService,
        bool isSuperAdmin,
        string? scopedStoreId,
        ExpenseAccount? existing)
    {
        InitializeComponent();
        _expenses = expenses;
        _storeService = storeService;
        _isSuperAdmin = isSuperAdmin;
        _scopedStoreId = scopedStoreId;
        _existing = existing;

        CategoryCombo.ItemsSource = ExpenseEnums.CommonCategories;
        StorePanel.Visibility = isSuperAdmin ? Visibility.Visible : Visibility.Collapsed;

        Loaded += async (_, _) => await InitAsync();
    }

    private async Task InitAsync()
    {
        if (_isSuperAdmin)
        {
            var items = new List<Store> { new() { Id = string.Empty, Name = "Business Level (Global)" } };
            try { items.AddRange(await _storeService.GetAllAsync()); }
            catch { /* leave just the business-level option */ }
            StoreCombo.ItemsSource = items;
            // "null" sentinel (business scope filter) maps to the business-level option.
            var targetId = _existing?.ScopeStoreId ?? (_scopedStoreId == "null" ? null : _scopedStoreId);
            StoreCombo.SelectedItem =
                items.FirstOrDefault(s => s.Id == (targetId ?? string.Empty)) ?? items[0];
        }

        if (_existing != null)
        {
            HeaderText.Text = "💰  Edit Expense Account";
            Title = "Edit Expense Account";
            NameBox.Text = _existing.Name;
            CategoryCombo.Text = _existing.Category;
            ContactBox.Text = _existing.ContactPerson;
            PhoneBox.Text = _existing.Phone;
            EmailBox.Text = _existing.Email;
            AddressBox.Text = _existing.Address;
            NotesBox.Text = _existing.Notes;
            OpeningPanel.Visibility = Visibility.Collapsed;   // opening balance is create-only
            StoreCombo.IsEnabled = false;                     // scope is fixed after creation
        }
    }

    private string? SelectedStoreId()
    {
        if (!_isSuperAdmin) return null; // server pins store users to their own store
        var id = (StoreCombo.SelectedItem as Store)?.Id;
        return string.IsNullOrEmpty(id) ? null : id;
    }

    private static string? Trim(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(NameBox.Text))
        {
            DialogService.Warning("Account name is required.", "Expense Account");
            return;
        }
        if (string.IsNullOrWhiteSpace(CategoryCombo.Text))
        {
            DialogService.Warning("Category is required.", "Expense Account");
            return;
        }

        SaveBtn.IsEnabled = false;
        try
        {
            if (_existing == null)
            {
                decimal.TryParse(OpeningBox.Text, out var opening);
                var req = new CreateExpenseAccountRequest
                {
                    Name = NameBox.Text.Trim(),
                    Category = CategoryCombo.Text.Trim(),
                    StoreId = SelectedStoreId(),
                    ContactPerson = Trim(ContactBox.Text),
                    Phone = Trim(PhoneBox.Text),
                    Email = Trim(EmailBox.Text),
                    Address = Trim(AddressBox.Text),
                    OpeningBalance = opening < 0 ? 0 : opening,
                    Notes = Trim(NotesBox.Text),
                };
                await _expenses.CreateAccountAsync(req);
            }
            else
            {
                var req = new UpdateExpenseAccountRequest
                {
                    Name = NameBox.Text.Trim(),
                    Category = CategoryCombo.Text.Trim(),
                    ContactPerson = Trim(ContactBox.Text),
                    Phone = Trim(PhoneBox.Text),
                    Email = Trim(EmailBox.Text),
                    Address = Trim(AddressBox.Text),
                    Notes = Trim(NotesBox.Text),
                    IsActive = _existing.IsActive,
                };
                await _expenses.UpdateAccountAsync(_existing.Id, req);
            }
            DialogResult = true;
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "Expense Account");
            SaveBtn.IsEnabled = true;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
