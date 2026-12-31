using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;
using POS.Client.ViewModels.Staffing;

namespace POS.Client.Views.Staff;

/// <summary>Opens the Staff screen's windows, each owned by the main window.</summary>
public class StaffDialogs : IStaffDialogs
{
    private readonly IServiceProvider _services;

    public StaffDialogs(IServiceProvider services) => _services = services;

    private T Get<T>() where T : notnull => _services.GetRequiredService<T>();

    private static bool? Show(Window window)
    {
        window.Owner = Application.Current.MainWindow;
        return window.ShowDialog();
    }

    public bool Confirm(string message, string title) => DialogService.Confirm(message, title);

    public void Info(string message, string title) => DialogService.Info(message, title);

    public bool StaffForm(Models.Staff? staff)
    {
        var viewModel = new StaffFormViewModel(Get<IStaffService>(), Get<IStoreService>(),
            Get<IPermissionService>(), Get<IAuthService>(), staff);
        Show(new StaffFormWindow(viewModel));
        return viewModel.Saved;
    }

    public StaffPayOutcome PaySalary(StaffOverviewRow row)
    {
        var viewModel = new StaffPayViewModel(Get<IStaffService>(), Get<ICashBankService>(),
            Get<IPermissionService>(), row);
        Show(new StaffPayWindow(viewModel));
        if (viewModel.AdvanceRequested) return StaffPayOutcome.AdvanceRequested;
        return viewModel.Changed ? StaffPayOutcome.Changed : StaffPayOutcome.None;
    }

    public void GiveAdvance(Models.Staff staff, decimal advanceOwed) =>
        Show(new GiveAdvanceWindow(ActivatorUtilities.CreateInstance<GiveAdvanceViewModel>(_services, staff, advanceOwed)));

    public bool Settle(StaffBalance balance, bool receive, bool goods) =>
        Show(new StaffSettlementWindow(Get<IStaffSettlementService>(), Get<ICashBankService>(), balance, receive, goods)) == true;

    public async Task<bool> GiveBonusAsync(Models.Staff staff)
    {
        var option = new BonusStaffOption(staff.Id, $"{staff.Name} ({staff.StaffCode})", staff.StoreRef?.Id);
        var viewModel = new GiveBonusViewModel(Get<IStaffBonusService>(), Get<ICashBankService>(), new[] { option }, option.Id);
        await viewModel.LoadAccountsAsync();
        Show(new GiveBonusWindow(viewModel));
        return viewModel.IsSaved;
    }

    public bool SetIncentive(Models.Staff? staff) => Incentive(staff, existing: null);

    public bool EditIncentive(StaffIncentive incentive) => Incentive(null, incentive);

    private bool Incentive(Models.Staff? staff, StaffIncentive? existing)
    {
        var viewModel = new IncentiveEditViewModel(Get<IStaffIncentiveService>(), Get<IStaffService>(),
            Get<IPermissionService>(), staff, existing);
        Show(new IncentiveWindow(viewModel));
        return viewModel.Saved;
    }

    public bool Deactivate(Models.Staff staff)
    {
        var viewModel = new DeactivateStaffViewModel(Get<IStaffService>(), staff);
        if (Show(new DeactivateStaffWindow(viewModel)) != true) return false;
        DialogService.Info(viewModel.ResultMessage, "Staff Deactivated");
        return true;
    }

    public StaffReactivation Reactivate(Models.Staff staff)
    {
        var viewModel = new ReactivateStaffViewModel(Get<IStaffService>(), staff,
            Get<IPermissionService>().CanRead(Constants.AppModules.StaffSalary));
        var window = new ReactivateStaffWindow(viewModel);
        if (Show(window) != true) return StaffReactivation.Cancelled;
        return window.OpenSalaryRequested
            ? new StaffReactivation(false, true, viewModel.PendingSalaryMonth)
            : new StaffReactivation(true, false, null);
    }

    public void PrintSlip(StaffSalary salary, Business? business) =>
        Show(new SalarySlipPrintWindow(SalarySlipPrintData.From(salary, business)));
}
