using POS.Client.Models.Labels;

namespace POS.Client.Services.Labels;

public interface ILabelTemplateStore
{
    /// <summary>Returns all available templates (built-in first, followed by custom templates).</summary>
    IReadOnlyList<LabelTemplate> GetAll();

    /// <summary>Finds a template by its unique ID.</summary>
    LabelTemplate? GetById(Guid id);

    /// <summary>Returns the default template (built-in 48x20 unless user marked another as default).</summary>
    LabelTemplate GetDefault();

    /// <summary>Saves a custom template (creates or updates). Throws if attempting to modify a built-in template.</summary>
    void Save(LabelTemplate template);

    /// <summary>Deletes a custom template. Returns false if the template is built-in or does not exist.</summary>
    bool Delete(Guid id);

    /// <summary>Gets the remembered last-used template ID for a screen.</summary>
    Guid? GetLastUsedTemplateId(string screenKey);

    /// <summary>Remembers the last-used template ID for a screen.</summary>
    void SetLastUsedTemplateId(string screenKey, Guid templateId);

    /// <summary>Serializes a single template to JSON string for file export.</summary>
    string ExportToJson(LabelTemplate template);

    /// <summary>Deserializes and validates a single template from JSON string, assigning a new ID.</summary>
    LabelTemplate ImportFromJson(string json);
}
