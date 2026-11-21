using System.Windows.Input;
using POS.Client.Constants;
using POS.Client.Services.Help;
using POS.Client.ViewModels.Help;
using Xunit;

namespace POS.Client.Tests.Help;

public class ShortcutRegistryTests
{
    private static readonly ShortcutRegistry Registry = new(HelpTestSupport.LoadEmbedded());

    [Fact]
    public void Matches_ExactGesture_Only()
    {
        Assert.True(Registry.Matches(ShortcutIds.Help, Key.F1, ModifierKeys.None));
        Assert.False(Registry.Matches(ShortcutIds.Help, Key.F1, ModifierKeys.Shift));
        Assert.False(Registry.Matches(ShortcutIds.Help, Key.F2, ModifierKeys.None));
    }

    [Fact]
    public void Matches_QuestionMark_IsShiftOemQuestion()
        => Assert.True(Registry.Matches(ShortcutIds.HelpAlt, Key.OemQuestion, ModifierKeys.Shift));

    [Fact]
    public void Matches_ExportShortcuts_NeedCtrlAndShift()
    {
        var ctrlShift = ModifierKeys.Control | ModifierKeys.Shift;
        Assert.True(Registry.Matches(ShortcutIds.ExportExcel, Key.E, ctrlShift));
        Assert.True(Registry.Matches(ShortcutIds.ExportPdf, Key.P, ctrlShift));
        Assert.False(Registry.Matches(ShortcutIds.ExportExcel, Key.E, ModifierKeys.Control));
    }

    [Fact]
    public void UnknownId_NeverMatches_AndHasNoDisplay()
    {
        Assert.False(Registry.Matches("no.such.id", Key.F1, ModifierKeys.None));
        Assert.Equal(string.Empty, Registry.Display("no.such.id"));
    }

    [Fact]
    public void Display_ReturnsTheDocumentedText()
        => Assert.Equal("Ctrl+Shift+E", Registry.Display(ShortcutIds.ExportExcel));
}

public class HelpViewModelTests
{
    private static HelpViewModel Create(FakePermissions? permissions = null)
        => new(HelpTestSupport.LoadEmbedded(), permissions ?? new FakePermissions(true));

    [Fact]
    public void ShowFor_Screen_SelectsThatScreensSection()
    {
        var vm = Create();
        vm.ShowFor("SaleReturn");

        Assert.Equal("saleReturn", vm.SelectedSection?.Id);
        Assert.Contains(vm.VisibleShortcuts, s => s.Display == "F10" && s.Action.Contains("Exchange search"));
        Assert.False(vm.ShowHowToOnly);
    }

    [Fact]
    public void ShowFor_UnknownScreen_FallsBackToGlobal()
    {
        var vm = Create();
        vm.ShowFor("NoSuchScreen");

        Assert.Equal(HelpContentKeys.GlobalSectionId, vm.SelectedSection?.Id);
    }

    [Fact]
    public void ShowFor_HowToTarget_ListsGuidesWithoutShortcuts()
    {
        var vm = Create();
        vm.ShowFor(HelpTargets.HowTo);

        Assert.True(vm.ShowHowToOnly);
        Assert.Empty(vm.VisibleShortcuts);
        Assert.NotEmpty(vm.VisibleTopics);
    }

    [Fact]
    public void PickingASection_LeavesHowToView()
    {
        var vm = Create();
        vm.ShowFor(HelpTargets.HowTo);
        vm.SelectedSection = vm.Sections.First(s => s.Id == "sale");

        Assert.False(vm.ShowHowToOnly);
        Assert.Contains(vm.VisibleShortcuts, s => s.Id == "sale.hold");
    }

    [Fact]
    public void Search_SpansSections_AndClearingRestoresTheSection()
    {
        var vm = Create();
        vm.ShowFor("Sales");

        vm.SearchText = "discount";
        vm.ApplySearchNow();
        Assert.Contains(vm.VisibleShortcuts, s => s.Section == "purchase");
        Assert.Contains(vm.VisibleShortcuts, s => s.Display == "Alt+D");

        vm.SearchText = string.Empty;
        Assert.Equal("Sale Invoice", vm.Heading);
    }

    [Fact]
    public void Search_WithNoMatch_FlagsEmptyResults()
    {
        var vm = Create();
        vm.SearchText = "zzzunknownword";
        vm.ApplySearchNow();

        Assert.True(vm.HasNoResults);
    }

    [Fact]
    public void StoreUserWithoutStaffModule_DoesNotSeeStaffSection()
    {
        var vm = Create(new FakePermissions(false, AppModules.Sales));

        Assert.DoesNotContain(vm.Sections, s => s.Id == "staff");
        Assert.Contains(vm.Sections, s => s.Id == "sale");
    }

    [Fact]
    public void ShowAllSectionsOff_LimitsListToCurrentAndGlobal()
    {
        var vm = Create();
        vm.ShowFor("Sales");
        vm.ShowAllSections = false;

        Assert.Equal(new[] { HelpContentKeys.GlobalSectionId, "sale" }, vm.Sections.Select(s => s.Id).OrderBy(i => i != HelpContentKeys.GlobalSectionId));
        Assert.Equal("sale", vm.SelectedSection?.Id);
    }

    [Fact]
    public void BuildPlainText_ContainsHeadingKeysAndSteps()
    {
        var vm = Create();
        vm.ShowFor("Sales");
        var text = vm.BuildPlainText();

        Assert.StartsWith("Sale Invoice", text);
        Assert.Contains("F3", text);
        Assert.Contains("1. ", text);
    }

    [Fact]
    public void CorruptContent_ShowsAnErrorInsteadOfCrashing()
    {
        var vm = new HelpViewModel(HelpContentService.FromJson("{ not json"), new FakePermissions(true));

        Assert.True(vm.HasError);
        Assert.True(vm.HasNoResults);
    }
}
