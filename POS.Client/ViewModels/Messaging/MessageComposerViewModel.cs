using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Messaging;

/// <summary>
/// The message window: pick a template, change the text, see it with the person's own details and open WhatsApp
/// with it typed. Works for one person or a queue of them. It never says a message was sent - only WhatsApp knows.
/// </summary>
public sealed partial class MessageComposerViewModel : ObservableObject
{
    private readonly IMessageTemplateService _templateService;
    private readonly IExternalLinkOpener _links;
    private readonly IClipboardService _clipboard;
    private readonly IPaymentReminderService _reminders;
    private readonly IPermissionService _permissions;
    private readonly string _business;

    public MessageComposerViewModel(
        IReadOnlyList<MessageRecipient> recipients,
        IMessageTemplateService templates,
        IExternalLinkOpener links,
        IClipboardService clipboard,
        IPaymentReminderService reminders,
        IPermissionService permissions,
        string business)
    {
        if (recipients.Count == 0) throw new ArgumentException("A message needs at least one person.", nameof(recipients));
        _templateService = templates;
        _links = links;
        _clipboard = clipboard;
        _reminders = reminders;
        _permissions = permissions;
        _business = business;
        for (var i = 0; i < recipients.Count; i++) Queue.Add(new MessageQueueItem(i + 1, recipients[i]));
        _current = Queue[0];
    }

    // ── Templates ──────────────────────────────────────────────
    public ObservableCollection<MessageTemplate> Templates { get; } = new();
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EditTemplateCommand), nameof(DeleteTemplateCommand))]
    [NotifyPropertyChangedFor(nameof(DeleteButtonText))]
    private MessageTemplate? _selectedTemplate;
    [ObservableProperty] private string _templateNote = string.Empty;

    /// <summary>False until the server's own list is shown: the standard texts cannot be changed without it.</summary>
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CanManageTemplates))] private bool _serverHasTemplates;

    /// <summary>New / Edit / Delete: head office with Sales update.</summary>
    public bool CanManageTemplates =>
        ServerHasTemplates && _permissions.IsCentralUser && _permissions.CanUpdate(AppModules.Sales);

    /// <summary>A standard text with changes is not deleted but put back.</summary>
    public string DeleteButtonText => IsChangedStandardText(SelectedTemplate) ? "Reset" : "Delete";

    private static bool IsChangedStandardText(MessageTemplate? template) =>
        template is { IsSaved: true } && !string.IsNullOrEmpty(template.Key);

    /// <summary>Set by the window: shows the editor, true when it saved.</summary>
    public Func<MessageTemplateEditorViewModel, bool>? ShowEditor { get; set; }

    public Func<string, string, bool> Confirm { get; set; } = DialogService.Confirm;

    partial void OnSelectedTemplateChanged(MessageTemplate? value)
    {
        if (value != null) Text = value.Body;
    }

    [RelayCommand]
    public async Task LoadAsync() => await LoadTemplatesAsync(null);

    private async Task LoadTemplatesAsync(string? selectName)
    {
        List<MessageTemplate>? saved = null;
        var note = string.Empty;
        try
        {
            saved = await _templateService.GetAllAsync();
            if (saved == null) note = MessagingConstants.OldServerNote;
        }
        catch (Exception ex) { note = MessagingConstants.LoadFailedNote + ex.Message; }

        ServerHasTemplates = saved != null;
        TemplateNote = note;
        Templates.Clear();
        foreach (var t in saved ?? MessagingConstants.BuiltIns()) Templates.Add(t);

        // Someone who owes money most likely needs the payment text first.
        var preferred = Templates.FirstOrDefault(t => t.Name == selectName)
                        ?? (selectName == null && Current.Recipient.Due > 0
                            ? Templates.FirstOrDefault(t => t.Key == MessagingConstants.PaymentDueKey) : null)
                        ?? Templates.FirstOrDefault();
        SelectedTemplate = preferred;
    }

    [RelayCommand]
    private async Task NewTemplateAsync()
    {
        if (!CanManageTemplates) return;
        var editor = new MessageTemplateEditorViewModel(_templateService, null, Text);
        if (ShowEditor?.Invoke(editor) == true) await LoadTemplatesAsync(editor.Name.Trim());
    }

    private bool CanEditTemplate() => SelectedTemplate != null;

    [RelayCommand(CanExecute = nameof(CanEditTemplate))]
    private async Task EditTemplateAsync()
    {
        if (!CanManageTemplates || SelectedTemplate == null) return;
        var editor = new MessageTemplateEditorViewModel(_templateService, SelectedTemplate);
        if (ShowEditor?.Invoke(editor) == true) await LoadTemplatesAsync(editor.Name.Trim());
    }

    // A standard text that was never changed has nothing to delete.
    private bool CanDeleteTemplate() => SelectedTemplate is { IsSaved: true };

    [RelayCommand(CanExecute = nameof(CanDeleteTemplate))]
    private async Task DeleteTemplateAsync()
    {
        if (!CanManageTemplates || SelectedTemplate is not { IsSaved: true } template) return;
        var reset = IsChangedStandardText(template);
        var question = reset
            ? $"Remove your changes to \"{template.Name}\" and go back to the standard text?"
            : $"Delete the template \"{template.Name}\"?";
        if (!Confirm(question, reset ? "Reset template" : "Delete template")) return;
        try
        {
            await _templateService.DeleteAsync(template.Id!);
        }
        catch (Exception ex)
        {
            Report(ex.Message, true);
            return;
        }
        await LoadTemplatesAsync(null);
    }

    // ── The message ────────────────────────────────────────────
    public IReadOnlyList<MessagePlaceholder> Placeholders => MessagePlaceholders.All;

    [ObservableProperty] private string _text = string.Empty;

    partial void OnTextChanged(string value) => RefreshMessage();

    public string Preview => MessagePlaceholders.Fill(Text, Current.Recipient, _business);
    public string CountText => $"{Preview.Length} characters";

    public string WarningText
    {
        get
        {
            var lines = MessagePlaceholders.Missing(Text, Current.Recipient, _business).ToList();
            var unknown = MessagePlaceholders.Unknown(Text);
            if (unknown.Count > 0) lines.Add($"Not a known detail, it stays as typed: {string.Join(", ", unknown)}");
            if (WhatsAppLink.Mobile(Current.Recipient.Mobile) == null) lines.Add(MessagingConstants.InvalidMobile);
            else if (WhatsAppLink.Build(Current.Recipient.Mobile, Preview)!.Length > MessagingConstants.LongLinkLength)
                lines.Add(MessagingConstants.LongLinkNote);
            return string.Join(Environment.NewLine, lines);
        }
    }

    // ── The queue ──────────────────────────────────────────────
    public ObservableCollection<MessageQueueItem> Queue { get; } = new();

    [ObservableProperty]
    private MessageQueueItem _current;

    partial void OnCurrentChanged(MessageQueueItem value) => RefreshMessage();

    public bool IsQueue => Queue.Count > 1;
    public string ProgressText => $"{Current.Number} of {Queue.Count}";

    public string QueueSummary =>
        $"{Queue.Count(q => q.IsOpened)} opened · {Queue.Count(q => q.IsSkipped)} skipped · " +
        $"{Queue.Count(q => q.Status == QueueStatus.Waiting)} left";

    public string HeadingText => Current.Recipient.DisplayName;

    public string SubHeadingText
    {
        get
        {
            var r = Current.Recipient;
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(r.Name)) parts.Add(r.Mobile);
            if (r.Due > 0) parts.Add($"Due {SessionMoney.Compact(r.Due.Value)}");
            if (!string.IsNullOrWhiteSpace(r.StoreName)) parts.Add(r.StoreName);
            return string.Join("   ·   ", parts);
        }
    }

    public string OpenButtonText => !IsQueue ? MessagingConstants.OpenText
        : Current.Status == QueueStatus.Opened ? MessagingConstants.OpenAgainText
        : MessagingConstants.OpenNextText;

    [ObservableProperty] private string _statusText = string.Empty;
    [ObservableProperty] private bool _statusIsProblem;

    private void Report(string message, bool problem = false)
    {
        StatusIsProblem = problem;
        StatusText = message;
    }

    private bool CanOpen() => !string.IsNullOrWhiteSpace(Text)
                              && WhatsAppLink.Mobile(Current.Recipient.Mobile) != null
                              && !MessagePlaceholders.AsksForNothingDue(Text, Current.Recipient);

    [RelayCommand(CanExecute = nameof(CanOpen))]
    private void Open()
    {
        var link = WhatsAppLink.Build(Current.Recipient.Mobile, Preview);
        if (link == null) return;
        try
        {
            _links.Open(link);
        }
        catch (Exception ex)
        {
            Report(MessagingConstants.OpenFailed(ex.Message), true);
            return;
        }
        var opened = Current;
        opened.Status = QueueStatus.Opened;
        Report(MessagingConstants.Opened(opened.Recipient.DisplayName));
        MoveOn();
    }

    private bool CanSkip() => IsQueue && Current.Status == QueueStatus.Waiting;

    [RelayCommand(CanExecute = nameof(CanSkip))]
    private void Skip()
    {
        Current.Status = QueueStatus.Skipped;
        Report(string.Empty);
        MoveOn();
    }

    // The next person still waiting, looking forward first; when none is left the current one stays.
    private void MoveOn()
    {
        var next = Queue.Skip(Current.Number).Concat(Queue.Take(Current.Number))
            .FirstOrDefault(q => q.Status == QueueStatus.Waiting);
        if (next != null) Current = next;
        else RefreshMessage();
    }

    [RelayCommand]
    private void Copy()
    {
        if (string.IsNullOrWhiteSpace(Text)) Report(MessagingConstants.EmptyText, true);
        else if (_clipboard.TrySetText(Preview)) Report(MessagingConstants.Copied);
        else Report(MessagingConstants.CopyFailed, true);
    }

    // ── Official payment reminder (the server sends it) ────────
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(SendReminderCommand))] private bool _isSendingReminder;

    public bool ShowReminder => Current.Recipient.Due > 0
                                && !string.IsNullOrEmpty(Current.Recipient.CustomerId)
                                && _permissions.CanRead(AppModules.Parties);

    private bool CanSendReminder() => ShowReminder && !IsSendingReminder && !Current.ReminderAsked;

    [RelayCommand(CanExecute = nameof(CanSendReminder))]
    private async Task SendReminderAsync()
    {
        if (!CanSendReminder()) return;
        var item = Current;
        var person = item.Recipient;
        if (!Confirm($"Send the official WhatsApp payment reminder to {person.DisplayName} ({person.Mobile})?",
                PaymentReminderText.Title)) return;

        IsSendingReminder = true;
        item.ReminderAsked = true;
        Report($"Sending the reminder to {person.DisplayName}…");
        try
        {
            var result = await _reminders.SendAsync(person.CustomerId);
            var (outcome, message) = PaymentReminderText.Describe(result, person.DisplayName, person.Mobile);
            Report(message, outcome != ReminderOutcome.Sent);
        }
        catch (Exception ex)
        {
            // Nothing is known to have gone out, so it may be tried again.
            item.ReminderAsked = false;
            Report($"Reminder for {person.DisplayName} could not be sent: {ex.Message}", true);
        }
        finally { IsSendingReminder = false; }
    }

    // Everything that reads the text or the current person.
    private void RefreshMessage()
    {
        foreach (var name in new[]
        {
            nameof(Preview), nameof(CountText), nameof(WarningText), nameof(ProgressText), nameof(QueueSummary),
            nameof(HeadingText), nameof(SubHeadingText), nameof(OpenButtonText), nameof(ShowReminder),
        })
            OnPropertyChanged(name);
        OpenCommand.NotifyCanExecuteChanged();
        SkipCommand.NotifyCanExecuteChanged();
        SendReminderCommand.NotifyCanExecuteChanged();
    }
}
