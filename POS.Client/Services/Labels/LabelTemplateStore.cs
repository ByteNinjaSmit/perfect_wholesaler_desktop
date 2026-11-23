using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using POS.Client.Constants;
using POS.Client.Models.Labels;

namespace POS.Client.Services.Labels;

/// <summary>
/// Persists custom barcode label templates and last-used template preferences to
/// %AppData%\PerfectWholesaler\label-templates.json using atomic writes and a tolerant loader.
/// </summary>
public sealed class LabelTemplateStore : ILabelTemplateStore
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _filePath;
    private readonly object _lock = new();

    private readonly List<LabelTemplate> _customTemplates = new();
    private readonly Dictionary<string, Guid> _lastUsedTemplateIds = new(StringComparer.OrdinalIgnoreCase);
    private Guid? _userDefaultTemplateId;

    public sealed class StorageEnvelope
    {
        public int Version { get; set; } = 1;
        public Guid? DefaultTemplateId { get; set; }
        public Dictionary<string, Guid> LastUsedTemplateIds { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public List<LabelTemplate> CustomTemplates { get; set; } = new();
    }

    public LabelTemplateStore(string? filePath = null)
    {
        _filePath = filePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "PerfectWholesaler",
            LabelDesignerConstants.TemplatesFileName);

        Load();
    }

    private void Load()
    {
        lock (_lock)
        {
            _customTemplates.Clear();
            _lastUsedTemplateIds.Clear();
            _userDefaultTemplateId = null;

            if (!File.Exists(_filePath)) return;

            try
            {
                var json = File.ReadAllText(_filePath);
                var envelope = JsonSerializer.Deserialize<StorageEnvelope>(json, JsonOpts);
                if (envelope != null)
                {
                    _userDefaultTemplateId = envelope.DefaultTemplateId;
                    if (envelope.LastUsedTemplateIds != null)
                    {
                        foreach (var kvp in envelope.LastUsedTemplateIds)
                            _lastUsedTemplateIds[kvp.Key] = kvp.Value;
                    }
                    if (envelope.CustomTemplates != null)
                    {
                        foreach (var t in envelope.CustomTemplates)
                        {
                            t.IsBuiltIn = false; // ensure custom templates cannot pose as built-in
                            _customTemplates.Add(t);
                        }
                    }
                }
            }
            catch
            {
                // Tolerant load: rename corrupted file to .bad so the app starts cleanly
                try
                {
                    var badPath = _filePath + ".bad";
                    if (File.Exists(badPath)) File.Delete(badPath);
                    File.Move(_filePath, badPath);
                }
                catch { /* best-effort rename */ }

                _customTemplates.Clear();
                _lastUsedTemplateIds.Clear();
                _userDefaultTemplateId = null;
            }
        }
    }

    private void Persist()
    {
        lock (_lock)
        {
            var envelope = new StorageEnvelope
            {
                Version = 1,
                DefaultTemplateId = _userDefaultTemplateId,
                LastUsedTemplateIds = new Dictionary<string, Guid>(_lastUsedTemplateIds, StringComparer.OrdinalIgnoreCase),
                CustomTemplates = _customTemplates.Select(t => t.Clone()).ToList()
            };

            var dir = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);

            var tempPath = _filePath + ".tmp." + Guid.NewGuid().ToString("N");
            var json = JsonSerializer.Serialize(envelope, JsonOpts);
            File.WriteAllText(tempPath, json);

            try
            {
                if (File.Exists(_filePath))
                {
                    File.Replace(tempPath, _filePath, null);
                }
                else
                {
                    File.Move(tempPath, _filePath);
                }
            }
            catch
            {
                // Fallback for filesystems that do not support atomic replace
                File.Move(tempPath, _filePath, overwrite: true);
            }
        }
    }

    public IReadOnlyList<LabelTemplate> GetAll()
    {
        lock (_lock)
        {
            var list = new List<LabelTemplate>();
            foreach (var b in BuiltInLabelTemplates.All)
            {
                var clone = b.Clone();
                if (_userDefaultTemplateId.HasValue)
                {
                    clone.IsDefault = clone.Id == _userDefaultTemplateId.Value;
                }
                list.Add(clone);
            }

            foreach (var c in _customTemplates)
            {
                var clone = c.Clone();
                if (_userDefaultTemplateId.HasValue)
                {
                    clone.IsDefault = clone.Id == _userDefaultTemplateId.Value;
                }
                list.Add(clone);
            }
            return list;
        }
    }

    public LabelTemplate? GetById(Guid id)
    {
        lock (_lock)
        {
            return GetAll().FirstOrDefault(t => t.Id == id);
        }
    }

    public LabelTemplate GetDefault()
    {
        lock (_lock)
        {
            var all = GetAll();
            var def = all.FirstOrDefault(t => t.IsDefault);
            return def ?? all.First();
        }
    }

    public void Save(LabelTemplate template)
    {
        if (template.IsBuiltIn || BuiltInLabelTemplates.All.Any(b => b.Id == template.Id))
        {
            throw new InvalidOperationException("Built-in templates cannot be modified. Duplicate the template to edit.");
        }

        lock (_lock)
        {
            var clone = template.Clone();
            clone.IsBuiltIn = false;

            int index = _customTemplates.FindIndex(t => t.Id == clone.Id);
            if (index >= 0)
            {
                _customTemplates[index] = clone;
            }
            else
            {
                _customTemplates.Add(clone);
            }

            if (clone.IsDefault)
            {
                _userDefaultTemplateId = clone.Id;
            }
            else if (_userDefaultTemplateId == clone.Id)
            {
                _userDefaultTemplateId = null;
            }

            Persist();
        }
    }

    public bool Delete(Guid id)
    {
        if (BuiltInLabelTemplates.All.Any(b => b.Id == id))
        {
            return false; // cannot delete built-in
        }

        lock (_lock)
        {
            int removed = _customTemplates.RemoveAll(t => t.Id == id);
            if (removed > 0)
            {
                if (_userDefaultTemplateId == id)
                    _userDefaultTemplateId = null;

                Persist();
                return true;
            }
            return false;
        }
    }

    public Guid? GetLastUsedTemplateId(string screenKey)
    {
        lock (_lock)
        {
            if (_lastUsedTemplateIds.TryGetValue(screenKey, out var id) && GetById(id) != null)
                return id;
            return null;
        }
    }

    public void SetLastUsedTemplateId(string screenKey, Guid templateId)
    {
        lock (_lock)
        {
            _lastUsedTemplateIds[screenKey] = templateId;
            Persist();
        }
    }

    public string ExportToJson(LabelTemplate template)
    {
        var exportTemplate = template.Clone();
        exportTemplate.IsBuiltIn = false;
        return JsonSerializer.Serialize(exportTemplate, JsonOpts);
    }

    public LabelTemplate ImportFromJson(string json)
    {
        var imported = JsonSerializer.Deserialize<LabelTemplate>(json, JsonOpts)
            ?? throw new InvalidOperationException("Invalid template JSON.");

        imported.Id = Guid.NewGuid();
        imported.IsBuiltIn = false;
        imported.IsDefault = false;
        if (string.IsNullOrWhiteSpace(imported.Name))
            imported.Name = "Imported Template";

        return imported;
    }
}
