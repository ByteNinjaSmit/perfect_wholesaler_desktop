using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Messaging;

/// <summary>New / Edit of one message template. Changing a standard text saves a copy that replaces it.</summary>
public sealed partial class MessageTemplateEditorViewModel : ObservableObject
{
    private readonly IMessageTemplateService _templates;
    private readonly MessageTemplate? _existing;

    public MessageTemplateEditorViewModel(IMessageTemplateService templates, MessageTemplate? existing, string initialBody = "")
    {
        _templates = templates;
        _existing = existing;
        _name = existing?.Name ?? string.Empty;
        _body = existing?.Body ?? initialBody;
    }

    public string Title => _existing == null ? "New template" : "Edit template";
    public int NameMaxLength => MessagingConstants.NameMaxLength;
    public int BodyMaxLength => MessagingConstants.BodyMaxLength;
    public IReadOnlyList<MessagePlaceholder> Placeholders => MessagePlaceholders.All;

    [ObservableProperty] private string _name;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CountText))] private string _body;
    [ObservableProperty] private string _errorMessage = string.Empty;
    [ObservableProperty] private bool _isSaving;

    public string CountText => $"{Body.Length} / {BodyMaxLength} characters";

    /// <summary>The template was saved: the window closes.</summary>
    public event Action? Saved;

    public string? Problem()
    {
        if (string.IsNullOrWhiteSpace(Name)) return "Give the template a name.";
        if (Name.Trim().Length > NameMaxLength) return $"The name can be at most {NameMaxLength} characters.";
        if (string.IsNullOrWhiteSpace(Body)) return "Write the message text.";
        if (Body.Trim().Length > BodyMaxLength) return $"The text can be at most {BodyMaxLength} characters.";
        var unknown = MessagePlaceholders.Unknown(Body);
        return unknown.Count > 0 ? $"Unknown: {string.Join(", ", unknown)}. Use the buttons above the text." : null;
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (IsSaving) return;
        ErrorMessage = Problem() ?? string.Empty;
        if (ErrorMessage.Length > 0) return;

        IsSaving = true;
        try
        {
            var request = new SaveMessageTemplateRequest
            {
                // The key ties a new copy to the standard text it replaces; a saved one keeps its own.
                Key = _existing is { IsSaved: false } ? _existing.Key : null,
                Name = Name.Trim(),
                Body = Body.Replace("\r\n", "\n").Trim(),
            };
            await _templates.SaveAsync(_existing?.Id, request);
            Saved?.Invoke();
        }
        catch (Exception ex) { ErrorMessage = ex.Message; }
        finally { IsSaving = false; }
    }
}
