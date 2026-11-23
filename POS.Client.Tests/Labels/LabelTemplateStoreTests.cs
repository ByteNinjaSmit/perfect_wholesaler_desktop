using System.IO;
using POS.Client.Models.Labels;
using POS.Client.Services.Labels;
using Xunit;

namespace POS.Client.Tests.Labels;

public sealed class LabelTemplateStoreTests : IDisposable
{
    private readonly string _testDir;
    private readonly string _testFile;

    public LabelTemplateStoreTests()
    {
        _testDir = Path.Combine(Path.GetTempPath(), "pw_label_tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testDir);
        _testFile = Path.Combine(_testDir, "test-templates.json");
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_testDir))
                Directory.Delete(_testDir, true);
        }
        catch { /* best-effort cleanup */ }
    }

    [Fact]
    public void NonExistentFile_ReturnsBuiltInTemplates()
    {
        var store = new LabelTemplateStore(_testFile);
        var templates = store.GetAll();

        Assert.Equal(4, templates.Count);
        Assert.All(templates, t => Assert.True(t.IsBuiltIn));
    }

    [Fact]
    public void SaveCustomTemplate_RoundTripsThroughJson()
    {
        var store = new LabelTemplateStore(_testFile);
        var custom = BuiltInLabelTemplates.Create48x20().Clone(asNewCustom: true);
        custom.Name = "My Custom 48x20";
        custom.Elements[0].FontSizePt = 12.0;

        store.Save(custom);

        // Reload from disk via new store instance
        var store2 = new LabelTemplateStore(_testFile);
        var loaded = store2.GetById(custom.Id);

        Assert.NotNull(loaded);
        Assert.Equal("My Custom 48x20", loaded.Name);
        Assert.False(loaded.IsBuiltIn);
        Assert.Equal(12.0, loaded.Elements[0].FontSizePt);
        Assert.Equal(5, store2.GetAll().Count); // 4 built-in + 1 custom
    }

    [Fact]
    public void SaveBuiltInTemplate_ThrowsInvalidOperationException()
    {
        var store = new LabelTemplateStore(_testFile);
        var builtIn = BuiltInLabelTemplates.Create48x20();

        Assert.Throws<InvalidOperationException>(() => store.Save(builtIn));
    }

    [Fact]
    public void Delete_CustomSucceeds_BuiltInReturnsFalse()
    {
        var store = new LabelTemplateStore(_testFile);
        var custom = BuiltInLabelTemplates.Create48x20().Clone(asNewCustom: true);
        store.Save(custom);

        Assert.True(store.Delete(custom.Id));
        Assert.Null(store.GetById(custom.Id));

        // Built-ins cannot be deleted
        Assert.False(store.Delete(BuiltInLabelTemplates.Id48x20));
        Assert.NotNull(store.GetById(BuiltInLabelTemplates.Id48x20));
    }

    [Fact]
    public void CorruptFile_RenamesToBad_AndFallsBackToBuiltInsWithoutThrowing()
    {
        File.WriteAllText(_testFile, "{ this is not valid json! ###");

        var store = new LabelTemplateStore(_testFile);
        var all = store.GetAll();

        Assert.Equal(4, all.Count);
        Assert.All(all, t => Assert.True(t.IsBuiltIn));
        Assert.True(File.Exists(_testFile + ".bad"));
    }

    [Fact]
    public void ScreenLastUsedTemplateId_PersistsAndLoads()
    {
        var store = new LabelTemplateStore(_testFile);
        var id = BuiltInLabelTemplates.Id66x35;

        store.SetLastUsedTemplateId("BarcodePrintWindow", id);

        var store2 = new LabelTemplateStore(_testFile);
        var retrieved = store2.GetLastUsedTemplateId("BarcodePrintWindow");

        Assert.Equal(id, retrieved);
        Assert.Null(store2.GetLastUsedTemplateId("OtherScreen"));
    }

    [Fact]
    public void SingleTemplate_ExportAndImport_RoundTrips()
    {
        var store = new LabelTemplateStore(_testFile);
        var custom = BuiltInLabelTemplates.Create70x40().Clone(asNewCustom: true);
        custom.Name = "Exported 70x40";

        var json = store.ExportToJson(custom);
        Assert.False(string.IsNullOrWhiteSpace(json));

        var imported = store.ImportFromJson(json);
        Assert.NotNull(imported);
        Assert.Equal("Exported 70x40", imported.Name);
        Assert.NotEqual(custom.Id, imported.Id); // imported gets fresh ID
        Assert.False(imported.IsBuiltIn);
    }
}
