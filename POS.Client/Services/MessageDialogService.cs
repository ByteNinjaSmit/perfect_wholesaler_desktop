using System.Windows;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Messaging;
using POS.Client.Views.Messaging;

namespace POS.Client.Services;

/// <summary>Opens the message window, so any screen can offer "Message" with a single dependency.</summary>
public interface IMessageDialogService
{
    void Show(IReadOnlyList<MessageRecipient> recipients);
}

public sealed class MessageDialogService : IMessageDialogService
{
    private const string FallbackBusinessName = "Perfect Wholesaler";

    private readonly IMessageTemplateService _templates;
    private readonly IExternalLinkOpener _links;
    private readonly IClipboardService _clipboard;
    private readonly IPaymentReminderService _reminders;
    private readonly IPermissionService _permissions;

    public MessageDialogService(
        IMessageTemplateService templates, IExternalLinkOpener links, IClipboardService clipboard,
        IPaymentReminderService reminders, IPermissionService permissions)
    {
        _templates = templates;
        _links = links;
        _clipboard = clipboard;
        _reminders = reminders;
        _permissions = permissions;
    }

    public void Show(IReadOnlyList<MessageRecipient> recipients)
    {
        if (recipients.Count == 0) return;
        var business = string.IsNullOrWhiteSpace(PrintBranding.BusinessName) ? FallbackBusinessName : PrintBranding.BusinessName;
        var vm = new MessageComposerViewModel(recipients, _templates, _links, _clipboard, _reminders, _permissions, business);
        var app = Application.Current;
        var owner = app?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive) ?? app?.MainWindow;
        new MessageWindow(vm) { Owner = owner }.ShowDialog();
    }
}
