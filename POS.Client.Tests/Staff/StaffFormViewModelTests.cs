using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Reports;
using POS.Client.ViewModels.Staffing;
using Xunit;

namespace POS.Client.Tests.Staff;

public class StaffFormViewModelTests
{
    private static StaffFormViewModel Form(FakeStaffService staff, CreditPermissions permissions, Models.Staff? existing = null) =>
        new(staff, CreditStub.Of<IStoreService>((_, _) => Task.FromResult(new List<Store>())), permissions,
            new FakeAuth(new UserInfo { Role = "super_admin" }), existing);

    [Fact]
    public async Task Save_NeedsAName_ThenSendsOnce()
    {
        var staff = new FakeStaffService();
        var vm = Form(staff, new CreditPermissions(superAdmin: true));
        var done = 0;
        vm.Completed += () => done++;
        await vm.InitCommand.ExecuteAsync(null);

        await vm.SaveCommand.ExecuteAsync(null);
        Assert.Empty(staff.Saved);
        Assert.NotEmpty(vm.ErrorMessage);

        vm.Name = "Asha";
        await vm.SaveCommand.ExecuteAsync(null);

        Assert.Equal("Asha", Assert.Single(staff.Saved).Name);
        Assert.True(vm.Saved);
        Assert.Equal(1, done);
    }

    [Fact]
    public async Task WithoutTheRight_NothingIsSaved()
    {
        var staff = new FakeStaffService();
        var vm = Form(staff, new CreditPermissions(rights: new[] { "staff" }));
        vm.Name = "Asha";

        await vm.SaveCommand.ExecuteAsync(null);

        Assert.False(vm.CanSave);
        Assert.Empty(staff.Saved);
    }
}
