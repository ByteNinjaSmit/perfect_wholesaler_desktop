using System.Reflection;
using System.Windows.Input;
using POS.Client.Constants;
using POS.Client.Models.Help;
using POS.Client.Services.Help;
using Xunit;

namespace POS.Client.Tests.Help;

public class HelpContentTests
{
    private static readonly HelpContentService Service = HelpTestSupport.LoadEmbedded();
    private static HelpContent Content => Service.Content;

    [Fact]
    public void EmbeddedJson_Parses_AndHasContent()
    {
        Assert.Null(Service.LoadError);
        Assert.NotEmpty(Content.Sections);
        Assert.NotEmpty(Content.Shortcuts);
        Assert.NotEmpty(Content.Topics);
    }

    [Fact]
    public void Ids_AreUnique()
    {
        AssertUnique(Content.Sections.Select(s => s.Id));
        AssertUnique(Content.Shortcuts.Select(s => s.Id));
        AssertUnique(Content.Topics.Select(t => t.Id));
    }

    [Fact]
    public void EverySectionReference_Exists()
    {
        var sections = Content.Sections.Select(s => s.Id).ToHashSet();
        Assert.All(Content.Shortcuts, s => Assert.Contains(s.Section, sections));
        Assert.All(Content.Topics, t => Assert.Contains(t.Section, sections));
        Assert.Contains(HelpContentKeys.GlobalSectionId, sections);
    }

    [Fact]
    public void EveryKeyAndModifier_Parses()
    {
        foreach (var s in Content.Shortcuts)
            Assert.True(ShortcutRegistry.TryParseGesture(s, out _, out _), $"{s.Id}: bad key/modifiers '{s.Key}' '{s.Modifiers}'");
    }

    [Fact]
    public void EveryShortcutAndTopic_HasDisplayText()
    {
        Assert.All(Content.Shortcuts, s =>
        {
            Assert.False(string.IsNullOrWhiteSpace(s.Display), s.Id);
            Assert.False(string.IsNullOrWhiteSpace(s.Action), s.Id);
        });
        Assert.All(Content.Topics, t =>
        {
            Assert.False(string.IsNullOrWhiteSpace(t.Title), t.Id);
            Assert.NotEmpty(t.Steps);
        });
    }

    [Fact]
    public void Overrides_ReferenceExistingShortcuts()
    {
        var ids = Content.Shortcuts.Select(s => s.Id).ToHashSet();
        foreach (var s in Content.Shortcuts)
            Assert.All(s.Overrides, o => Assert.Contains(o, ids));
    }

    [Fact]
    public void EveryShortcutIdConstant_ExistsInJson()
    {
        var constants = typeof(ShortcutIds)
            .GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToList();

        Assert.NotEmpty(constants);
        Assert.All(constants, id => Assert.NotNull(Service.FindShortcut(id)));
    }

    [Fact]
    public void NoDuplicateGesture_WithinAScreen_UnlessOverridden()
    {
        var global = Service.GetShortcuts(HelpContentKeys.GlobalSectionId);

        foreach (var section in Content.Sections)
        {
            // What can fire on a screen of this section: its own keys plus the global ones.
            var scope = section.Screens.Count > 0 && section.Id != HelpContentKeys.GlobalSectionId
                ? Service.GetShortcuts(section.Id).Concat(global).ToList()
                : Service.GetShortcuts(section.Id).ToList();

            foreach (var group in scope.GroupBy(Gesture).Where(g => g.Count() > 1))
            {
                var entries = group.ToList();
                for (var i = 0; i < entries.Count; i++)
                    for (var j = i + 1; j < entries.Count; j++)
                        Assert.True(Overrides(entries[i], entries[j]) || Overrides(entries[j], entries[i]),
                            $"Section '{section.Id}': {entries[i].Id} and {entries[j].Id} share gesture {group.Key}.");
            }
        }
    }

    [Fact]
    public void ScreenKeys_BelongToOneSectionOnly()
    {
        var screens = Content.Sections.SelectMany(s => s.Screens).Where(s => s != HelpContentKeys.GlobalScreen);
        AssertUnique(screens.Select(s => s.ToLowerInvariant()));
    }

    [Fact]
    public void SaleReturn_ShowsF10AsExchangeSearch()
    {
        var section = Service.SectionForScreen("SaleReturn");
        Assert.NotNull(section);
        var f10 = Service.GetShortcuts(section!.Id).Single(s => s.Display == "F10");
        Assert.Contains("Exchange search", f10.Action);
        Assert.Contains("global.reports", f10.Overrides);
    }

    [Theory]
    [InlineData("Sales", "sale")]
    [InlineData("sales", "sale")]
    [InlineData("CashTally", "cashSession")]
    [InlineData("SalesReport", "reports")]
    [InlineData("AuditLog", "audit")]
    [InlineData("GstReports", "gst")]
    [InlineData("Dashboard", "dashboard")]
    public void SectionForScreen_FindsTheScreensSection(string navKey, string expected)
        => Assert.Equal(expected, Service.SectionForScreen(navKey)?.Id);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("NoSuchScreen")]
    public void SectionForScreen_UnknownScreen_IsNull(string? navKey)
        => Assert.Null(Service.SectionForScreen(navKey));

    [Fact]
    public void Search_Discount_FindsAltD()
    {
        var result = Service.Search("discount");
        Assert.Contains(result.Shortcuts, s => s.Display == "Alt+D");
    }

    [Fact]
    public void Search_IsCaseInsensitive_AndRequiresEveryWord()
    {
        Assert.Equal(Service.Search("DISCOUNT").Shortcuts.Count, Service.Search("discount").Shortcuts.Count);

        var both = Service.Search("hold bill");
        Assert.Contains(both.Shortcuts, s => s.Id == "sale.hold");
        Assert.Empty(Service.Search("hold zzzunknownword").Shortcuts);
    }

    [Fact]
    public void Search_MatchesTopicStepsAndKeywords()
    {
        Assert.Contains(Service.Search("refund").Topics, t => t.Id == "saleReturn.howto.refundVsExchange");
        Assert.Contains(Service.Search("gstr-1").Topics, t => t.Id == "gst.howto.export");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Search_BlankText_ReturnsNothing(string? text)
    {
        var result = Service.Search(text);
        Assert.Empty(result.Shortcuts);
        Assert.Empty(result.Topics);
    }

    [Fact]
    public void GetSections_HidesSectionsTheUserLacksTheModuleFor()
    {
        var storeUser = new FakePermissions(false, AppModules.Sales);
        var titles = Service.GetSections(storeUser).Select(s => s.Id).ToList();

        Assert.Contains("sale", titles);
        Assert.Contains(HelpContentKeys.GlobalSectionId, titles);
        Assert.DoesNotContain("staff", titles);
        Assert.DoesNotContain("settings", titles);
    }

    [Fact]
    public void GetSections_AnyOfSeveralModules_ShowsTheSection()
    {
        var user = new FakePermissions(false, AppModules.StaffSalary);
        Assert.Contains(Service.GetSections(user), s => s.Id == "staff");
    }

    [Fact]
    public void GetSections_SuperAdmin_SeesEverything()
        => Assert.Equal(Content.Sections.Count, Service.GetSections(new FakePermissions(true)).Count);

    [Fact]
    public void Search_RespectsPermissions()
    {
        var noStaff = new FakePermissions(false, AppModules.Sales);
        Assert.DoesNotContain(Service.Search("payroll", noStaff).Topics, t => t.Section == "staff");
        Assert.Contains(Service.Search("payroll", new FakePermissions(true)).Topics, t => t.Section == "staff");
    }

    [Fact]
    public void CorruptJson_DoesNotThrow_AndReportsAnError()
    {
        var broken = HelpContentService.FromJson("{ not json");

        Assert.NotNull(broken.LoadError);
        Assert.Empty(broken.Content.Sections);
        Assert.Null(broken.SectionForScreen("Sales"));
        Assert.Empty(broken.Search("sale").Shortcuts);
    }

    private static string Gesture(ShortcutEntry s)
    {
        ShortcutRegistry.TryParseGesture(s, out var key, out var modifiers);
        return $"{modifiers}+{key}";
    }

    private static bool Overrides(ShortcutEntry a, ShortcutEntry b) => a.Overrides.Contains(b.Id);

    private static void AssertUnique(IEnumerable<string> values)
    {
        var dupes = values.GroupBy(v => v).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.True(dupes.Count == 0, "Duplicates: " + string.Join(", ", dupes));
    }
}
