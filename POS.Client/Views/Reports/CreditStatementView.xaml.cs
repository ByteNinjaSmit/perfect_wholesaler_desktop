using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using POS.Client.Services;
using POS.Client.ViewModels.Reports;
using POS.Client.Views.Common;
using POS.Client.Views.Staff;

namespace POS.Client.Views.Reports;

/// <summary>
/// Reports ▸ Credit Statement. Code-behind only opens the windows the view model asks for
/// (which window for which account is decided in <see cref="CreditStatementActions"/>).
/// </summary>
public partial class CreditStatementView : UserControl
{
    private readonly CreditStatementViewModel _vm;
    private readonly IServiceProvider _services;

    public CreditStatementView(CreditStatementViewModel vm, IServiceProvider services)
    {
        InitializeComponent();
        _vm = vm;
        _services = services;
        DataContext = vm;

        _vm.ShowWindow = Open;
        _vm.PropertyChanged += OnVmPropertyChanged;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.F5) return;
            _vm.RefreshCommand.Execute(null);
            e.Handled = true;
        };

        Loaded += async (_, _) =>
        {
            AccountsGrid.Focus();
            if (_vm.InitCommand.CanExecute(null))
                await _vm.InitCommand.ExecuteAsync(null);
            ApplyStoreColumnVisibility();
        };
        ApplyTabVisibility();
    }

    /// <summary>Opens the window for a request; true when the list should be reloaded afterwards.</summary>
    private bool Open(CreditWindowRequest request)
    {
        var owner = Window.GetWindow(this);
        switch (request)
        {
            case SettlementWindowRequest r:
                return new SettlementWindow(r.Settlement, r.Title) { Owner = owner }.ShowDialog() == true;
            case BranchReceiveRequest r:
                return new BranchReceiveWindow(r.ViewModel) { Owner = owner }.ShowDialog() == true;
            case StaffSettleRequest r:
                return new StaffSettlementWindow(r.Service, r.CashBank, r.Staff, r.ReceiveMode) { Owner = owner }.ShowDialog() == true;
            case ExpenseSettleRequest r:
                return new Expenses.SettlementWindow(r.Expenses, r.CashBank, r.Account, r.RefundMode) { Owner = owner }.ShowDialog() == true;
            // Statement windows can post money themselves, so the list is reloaded after they close.
            case PartyStatementRequest r:
                var statement = _services.GetRequiredService<PartyStatementViewModel>();
                if (r.Supplier) statement.PreselectSupplier(r.PartyId, r.Name, r.Mobile);
                else statement.PreselectCustomer(r.PartyId, r.Name, r.Mobile);
                new PartyStatementWindow(statement, r.Title, _services.GetRequiredService<IMessageDialogService>()) { Owner = owner }.ShowDialog();
                return true;
            case BranchStatementRequest r:
                new BranchStatementWindow(r.ViewModel) { Owner = owner }.ShowDialog();
                return true;
            case ExpenseStatementRequest r:
                new Expenses.ExpenseAccountDetailWindow(r.Expenses, r.CashBank, r.Account, r.CanCreate, r.CanDelete) { Owner = owner }.ShowDialog();
                return true;
            case AccountDetailRequest r:
                new CreditAccountDetailWindow(r.Detail) { Owner = owner }.ShowDialog();
                return false;
            default:
                return false;
        }
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CreditStatementViewModel.ShowStoreColumnForRows))
            ApplyStoreColumnVisibility();
        else if (e.PropertyName == nameof(CreditStatementViewModel.IsStatsTab))
            ApplyTabVisibility();
    }

    /// <summary>The Stats tab has its own figures: no summary cards, filters or page footer.</summary>
    private void ApplyTabVisibility() =>
        SummaryCards.Visibility = Filters.Visibility = Footer.Visibility =
            _vm.IsStatsTab ? Visibility.Collapsed : Visibility.Visible;

    private void ApplyStoreColumnVisibility() =>
        StoreColumn.Visibility = _vm.ShowStoreColumnForRows ? Visibility.Visible : Visibility.Collapsed;
}
