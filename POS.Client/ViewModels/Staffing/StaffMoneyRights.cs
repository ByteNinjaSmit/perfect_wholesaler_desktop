using POS.Client.Constants;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Staffing;

/// <summary>Money history is shown to anyone who may see one of its kinds; the server returns only those.</summary>
public static class StaffMoneyRights
{
    private static readonly string[] Modules = { AppModules.StaffSalary, AppModules.CashAdvances, AppModules.StaffIncentive };

    public static bool CanRead(IPermissionService permissions) => Modules.Any(permissions.CanRead);
    public static bool CanExport(IPermissionService permissions) => Modules.Any(permissions.CanExport);
}
