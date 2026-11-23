using System.IO;
using System.Threading;
using System.Windows.Input;
using POS.Client.Constants;
using POS.Client.Models.Labels;
using POS.Client.Services.Labels;
using POS.Client.Tests.Help;
using POS.Client.ViewModels.Labels;
using Xunit;

namespace POS.Client.Tests.Labels;

public sealed class LabelDesignerViewModelTests : IDisposable
{
    private readonly string _testDir;
    private readonly string _testFile;
    private readonly LabelTemplateStore _store;

    public LabelDesignerViewModelTests()
    {
        _testDir = Path.Combine(Path.GetTempPath(), "pw_vm_tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testDir);
        _testFile = Path.Combine(_testDir, "templates.json");
        _store = new LabelTemplateStore(_testFile);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_testDir))
                Directory.Delete(_testDir, true);
        }
        catch { /* cleanup */ }
    }

    private static void RunInSta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (error != null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
        }
    }

    [Fact]
    public void InitialLoad_LoadsBuiltIns_AndSelectsDefault()
    {
        RunInSta(() =>
        {
            var permissions = new FakePermissions(isSuperAdmin: true);
            var vm = new LabelDesignerViewModel(_store, permissions);

            Assert.Equal(4, vm.Templates.Count);
            Assert.NotNull(vm.SelectedTemplate);
            Assert.True(vm.SelectedTemplate.IsDefault);
            Assert.Equal("48 × 20 mm (4 cols)", vm.SelectedTemplate.Name);
            Assert.NotEmpty(vm.Elements);
        });
    }

    [Fact]
    public void RBAC_NonAdminWithoutProductsModule_CannotManage()
    {
        RunInSta(() =>
        {
            var permissions = new FakePermissions(isSuperAdmin: false, AppModules.Sales);
            var vm = new LabelDesignerViewModel(_store, permissions);

            Assert.False(vm.CanManage);
        });
    }

    [Fact]
    public void RBAC_SuperAdmin_CanManage()
    {
        RunInSta(() =>
        {
            var permissions = new FakePermissions(isSuperAdmin: true);
            var vm = new LabelDesignerViewModel(_store, permissions);

            Assert.True(vm.CanManage);
        });
    }

    [Fact]
    public void BuiltInTemplate_IsReadOnlyForEditing()
    {
        RunInSta(() =>
        {
            var permissions = new FakePermissions(isSuperAdmin: true);
            var vm = new LabelDesignerViewModel(_store, permissions);

            Assert.True(vm.IsBuiltIn);
            Assert.False(vm.CanEditProperties); // built-ins are read-only
        });
    }

    [Fact]
    public void DuplicateTemplate_CreatesCustomTemplate_AllowsEditing()
    {
        RunInSta(() =>
        {
            var permissions = new FakePermissions(isSuperAdmin: true);
            var vm = new LabelDesignerViewModel(_store, permissions);

            vm.DuplicateTemplateCommand.Execute(null);

            Assert.Equal(5, vm.Templates.Count);
            Assert.NotNull(vm.SelectedTemplate);
            Assert.False(vm.SelectedTemplate.IsBuiltIn);
            Assert.Contains("(Copy)", vm.SelectedTemplate.Name);
            Assert.True(vm.CanEditProperties);
        });
    }

    [Fact]
    public void NewTemplate_CreatesAndSelectsCustomTemplate()
    {
        RunInSta(() =>
        {
            var permissions = new FakePermissions(isSuperAdmin: true);
            var vm = new LabelDesignerViewModel(_store, permissions);

            vm.NewTemplateCommand.Execute(null);

            Assert.Equal(5, vm.Templates.Count);
            Assert.NotNull(vm.SelectedTemplate);
            Assert.False(vm.SelectedTemplate.IsBuiltIn);
            Assert.Equal("New Custom Label", vm.SelectedTemplate.Name);
        });
    }

    [Fact]
    public void NudgeElement_MovesPositionBySnapStep_WithinBounds()
    {
        RunInSta(() =>
        {
            var permissions = new FakePermissions(isSuperAdmin: true);
            var vm = new LabelDesignerViewModel(_store, permissions);

            // Duplicate so it's editable
            vm.DuplicateTemplateCommand.Execute(null);
            var el = vm.Elements.First();
            vm.SelectedElement = el;

            double initialX = el.XMm;
            double initialY = el.YMm;

            // Nudge right by 0.5 mm
            vm.NudgeElement(Key.Right, isShift: false);
            Assert.Equal(initialX + 0.5, el.XMm, precision: 2);

            // Shift + Nudge down by 2.0 mm
            vm.NudgeElement(Key.Down, isShift: true);
            Assert.Equal(initialY + 2.0, el.YMm, precision: 2);
        });
    }

    [Fact]
    public void Validation_TriggersWhenWidthExceedsSheet()
    {
        RunInSta(() =>
        {
            var permissions = new FakePermissions(isSuperAdmin: true);
            var vm = new LabelDesignerViewModel(_store, permissions);

            vm.DuplicateTemplateCommand.Execute(null);

            // Set width way too large for A4: 4 cols * 80 mm = 320 mm > 210 mm
            vm.WidthMm = 80;

            Assert.True(vm.HasErrors);
            Assert.Contains(vm.ValidationErrors, e => e.Contains("exceeds A4 sheet width"));
        });
    }
}
