using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>Saved message texts (/message-templates). Failures throw with the server's message.</summary>
public interface IMessageTemplateService
{
    /// <summary>Standard and saved templates; null when the server is too old to have them.</summary>
    Task<List<MessageTemplate>?> GetAllAsync();

    /// <summary>Updates the saved template <paramref name="id"/>, or adds one when it is null.</summary>
    Task SaveAsync(string? id, SaveMessageTemplateRequest request);

    Task DeleteAsync(string id);
}
