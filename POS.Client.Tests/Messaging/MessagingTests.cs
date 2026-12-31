using System.Net;
using System.Net.Http;
using System.Text;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Help;
using POS.Client.Tests.Reports;
using POS.Client.ViewModels.Messaging;
using Xunit;

namespace POS.Client.Tests.Messaging;

internal sealed class FakeLinks : IExternalLinkOpener
{
    public List<string> Opened { get; } = new();
    public Exception? Failure { get; set; }

    public void Open(string url)
    {
        if (Failure != null) throw Failure;
        Opened.Add(url);
    }
}

internal sealed class FakeTemplates : IMessageTemplateService
{
    public List<MessageTemplate>? Saved { get; set; } = MessagingConstants.BuiltIns().ToList();
    public Exception? Failure { get; set; }
    public List<(string? Id, SaveMessageTemplateRequest Request)> Saves { get; } = new();
    public List<string> Deleted { get; } = new();

    public Task<List<MessageTemplate>?> GetAllAsync() =>
        Failure != null ? Task.FromException<List<MessageTemplate>?>(Failure) : Task.FromResult(Saved?.ToList());

    public Task SaveAsync(string? id, SaveMessageTemplateRequest request)
    {
        Saves.Add((id, request));
        if (id == null) Saved!.Add(new MessageTemplate { Id = "new", Key = request.Key, Name = request.Name, Body = request.Body });
        return Task.CompletedTask;
    }

    public Task DeleteAsync(string id)
    {
        Deleted.Add(id);
        Saved!.RemoveAll(t => t.Id == id);
        return Task.CompletedTask;
    }
}

internal sealed class CountingReminders : IPaymentReminderService
{
    public List<string> Sent { get; } = new();
    public Func<Task<SendReminderResult>> Answer { get; set; } = () => Task.FromResult(new SendReminderResult { Sent = true });

    public Task<SendReminderResult> SendAsync(string partyId) { Sent.Add(partyId); return Answer(); }
    public Task<List<OverdueCustomer>> GetOverdueAsync(decimal? minAmount = null, int? minDays = null) => throw new NotSupportedException();
    public Task<SendBulkRemindersResult> SendBulkAsync(SendBulkRemindersRequest request) => throw new NotSupportedException();
    public Task<PaymentReminderHistoryPage> GetHistoryAsync(string? partyId = null, int page = 1, int limit = 30) => throw new NotSupportedException();
}

public class MessagingTests
{
    private const string Business = "Sample Traders";

    private readonly FakeTemplates _templates = new();
    private readonly FakeLinks _links = new();
    private readonly FakeClipboard _clipboard = new();
    private readonly CountingReminders _reminders = new();

    private static MessageRecipient Person(string name, string mobile = "9000000001", decimal? due = 1250, string link = "") => new()
    {
        CustomerId = "c-" + name, Name = name, Mobile = mobile, Due = due, LastBillNo = "124",
        LastBillDate = new DateTime(2026, 12, 5), BillLink = link, StoreName = "North Store",
    };

    private async Task<MessageComposerViewModel> Composer(IPermissionService? permissions = null, params MessageRecipient[] people)
    {
        var vm = new MessageComposerViewModel(people.Length > 0 ? people : new[] { Person("Asha") }, _templates, _links,
            _clipboard, _reminders, permissions ?? new FakePermissions(true), Business)
        {
            Confirm = (_, _) => true,
        };
        await vm.LoadAsync();
        return vm;
    }

    private static string TextOf(string link) => Uri.UnescapeDataString(link[(link.IndexOf("?text=", StringComparison.Ordinal) + 6)..]);

    // ── Link ──
    [Fact]
    public void Link_KeepsLineBreaksSymbolsMarathiHindiAndEmoji()
    {
        const string text = "नमस्कार आशा,\r\nनया स्टॉक आ गया है & offer #1 = 50% + more? 🎉\nधन्यवाद";
        var link = WhatsAppLink.Build("+91 90000-00001", text)!;

        Assert.StartsWith("https://wa.me/919000000001?text=", link);
        var query = link[(link.IndexOf('?') + 1)..];
        Assert.DoesNotContain('&', query);
        Assert.DoesNotContain('#', query);
        Assert.DoesNotContain(' ', query);
        Assert.DoesNotContain("%0D", query);
        Assert.Contains("%0A", query);
        Assert.Contains("%F0%9F%8E%89", query);
        Assert.Equal(text.Replace("\r\n", "\n"), TextOf(link));
    }

    [Theory]
    [InlineData("9000000001", "9000000001")]
    [InlineData("919000000001", "9000000001")]
    [InlineData("09000000001", "9000000001")]
    [InlineData("1234567890", null)]
    [InlineData("90000 0001", null)]
    [InlineData("900000000123", null)]
    [InlineData("९०००००००००", null)]
    [InlineData("9०००००००००", null)]
    [InlineData("9000000001&x=1", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Only_a_ten_digit_indian_mobile_gets_a_link(string? typed, string? expected) =>
        Assert.Equal(expected, WhatsAppLink.Mobile(typed));

    // ── Placeholders ──
    [Fact]
    public void Placeholders_AreFilledWithTheRecipientsOwnDetails()
    {
        var text = MessagePlaceholders.Fill("{name}|{business}|{store}|{due}|{last_bill}|{last_bill_date}|{bill_link}|{x}",
            Person("Asha", link: "https://example.test/i/1"), Business);
        Assert.Equal("Asha|Sample Traders|North Store|₹ 1,250|124|05 Dec 2026|https://example.test/i/1|{x}", text);
        Assert.Equal(new[] { "{x}" }, MessagePlaceholders.Unknown("{name} {x}"));
    }

    [Fact]
    public void NothingToFill_IsReported()
    {
        var person = new MessageRecipient { Mobile = "9000000001" };
        const string body = "Dear {name}, {due} is pending. {bill_link}";

        Assert.Equal("Dear Customer,  is pending. ", MessagePlaceholders.Fill(body, person, Business));
        var missing = MessagePlaceholders.Missing(body, person, Business);
        Assert.Equal(2, missing.Count);
        Assert.Contains("Nothing is due", missing[0]);
        Assert.Contains("{bill_link}", missing[1]);
    }

    // ── Composer ──
    [Fact]
    public async Task OnePerson_OpensWhatsApp_AndNeverClaimsItWasSent()
    {
        var vm = await Composer(null, Person("Asha", due: null));
        vm.Text = "Hello {name}\n{business}";

        Assert.False(vm.IsQueue);
        Assert.Equal(MessagingConstants.OpenText, vm.OpenButtonText);
        vm.OpenCommand.Execute(null);

        Assert.Equal("Hello Asha\nSample Traders", TextOf(Assert.Single(_links.Opened)));
        Assert.Equal(MessagingConstants.Opened("Asha"), vm.StatusText);
        Assert.DoesNotContain("sent", vm.StatusText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Queue_OpensNext_Skips_AndMarksWhatWasDone()
    {
        var vm = await Composer(null, Person("Asha"), Person("Bala", "9000000002"), Person("Chitra", "9000000003"));
        vm.Text = "Hi {name}";
        Assert.Equal("1 of 3", vm.ProgressText);
        Assert.Equal(MessagingConstants.OpenNextText, vm.OpenButtonText);

        vm.OpenCommand.Execute(null);
        Assert.Equal("2 of 3", vm.ProgressText);
        Assert.Equal("Hi Bala", vm.Preview);
        vm.SkipCommand.Execute(null);
        vm.OpenCommand.Execute(null);

        Assert.Equal(new[] { "Hi Asha", "Hi Chitra" }, _links.Opened.Select(TextOf));
        Assert.Equal(new[] { QueueStatus.Opened, QueueStatus.Skipped, QueueStatus.Opened }, vm.Queue.Select(q => q.Status));
        Assert.Equal("2 opened · 1 skipped · 0 left", vm.QueueSummary);
        // Nothing left waiting: the button now says what it would do.
        Assert.Equal(MessagingConstants.OpenAgainText, vm.OpenButtonText);
        Assert.False(vm.SkipCommand.CanExecute(null));
    }

    [Fact]
    public async Task BadNumber_OrEmptyText_CannotOpen()
    {
        var vm = await Composer(null, Person("Asha", "12345"));
        Assert.False(vm.OpenCommand.CanExecute(null));
        Assert.Contains(MessagingConstants.InvalidMobile, vm.WarningText);

        var ok = await Composer();
        ok.Text = "   ";
        Assert.False(ok.OpenCommand.CanExecute(null));
    }

    [Fact]
    public async Task PaymentText_IsNotOpened_ForSomebodyWhoOwesNothing()
    {
        var owes = new MessageRecipient { Name = "Asha", Mobile = "9000000001", Due = 500m };
        var clear = new MessageRecipient { Name = "Bala", Mobile = "9000000002", Due = 0m };
        var vm = await Composer(null, clear, owes);
        vm.Text = "Please pay {due}";

        Assert.False(vm.OpenCommand.CanExecute(null));
        vm.SkipCommand.Execute(null);
        Assert.True(vm.OpenCommand.CanExecute(null));
    }

    [Fact]
    public async Task OpenFailure_AndCopy_AreReported()
    {
        var vm = await Composer();
        _links.Failure = new InvalidOperationException("No browser.");
        vm.OpenCommand.Execute(null);
        Assert.True(vm.StatusIsProblem);
        Assert.Contains("No browser.", vm.StatusText);
        Assert.Equal(QueueStatus.Waiting, vm.Current.Status);

        vm.CopyCommand.Execute(null);
        Assert.Equal(vm.Preview, _clipboard.Text);
        Assert.False(vm.StatusIsProblem);
        _clipboard.Succeeds = false;
        vm.CopyCommand.Execute(null);
        Assert.Equal(MessagingConstants.CopyFailed, vm.StatusText);
    }

    [Fact]
    public async Task Templates_PaymentDueIsChosenForSomeoneWhoOwes()
    {
        var owing = await Composer(null, Person("Asha", due: 500));
        Assert.Equal(MessagingConstants.PaymentDueKey, owing.SelectedTemplate!.Key);
        Assert.Contains("{due}", owing.Text);

        var clear = await Composer(null, Person("Bala", due: 0));
        Assert.Equal("thank_you", clear.SelectedTemplate!.Key);
    }

    [Fact]
    public async Task OlderServer_OrFailure_ShowsStandardTexts_AndSaysWhy()
    {
        _templates.Saved = null;
        var old = await Composer();
        Assert.Equal(6, old.Templates.Count);
        Assert.Equal(MessagingConstants.OldServerNote, old.TemplateNote);
        Assert.False(old.CanManageTemplates);

        _templates.Failure = new HttpRequestException("Server returned 500.");
        var broken = await Composer();
        Assert.Contains("Server returned 500.", broken.TemplateNote);
        Assert.Equal(6, broken.Templates.Count);
        Assert.False(broken.CanManageTemplates);
    }

    [Fact]
    public async Task OnlyHeadOfficeWithSalesUpdate_ManagesTemplates()
    {
        Assert.True((await Composer(new FakePermissions(true))).CanManageTemplates);
        // Sales update but not head office (FakePermissions: central = super admin).
        Assert.False((await Composer(new FakePermissions(false, AppModules.Sales))).CanManageTemplates);
        Assert.False((await Composer(new CentralWithoutSales())).CanManageTemplates);
    }

    [Fact]
    public async Task EditingAStandardText_SavesAReplacement_AndDeletingItRestores()
    {
        var vm = await Composer(null, Person("Asha", due: 0));
        Assert.False(vm.DeleteTemplateCommand.CanExecute(null));
        vm.ShowEditor = editor =>
        {
            editor.Body = "Thanks {name}";
            editor.SaveCommand.Execute(null);
            return true;
        };
        await vm.EditTemplateCommand.ExecuteAsync(null);

        var (id, request) = Assert.Single(_templates.Saves);
        Assert.Null(id);
        Assert.Equal("thank_you", request.Key);
        Assert.Equal("Thanks {name}", request.Body);

        vm.SelectedTemplate = vm.Templates.Single(t => t.Id == "new");
        Assert.Equal("Reset", vm.DeleteButtonText);
        await vm.DeleteTemplateCommand.ExecuteAsync(null);
        Assert.Equal(new[] { "new" }, _templates.Deleted);
    }

    [Fact]
    public async Task Delete_AsksFirst()
    {
        _templates.Saved!.Add(new MessageTemplate { Id = "mine", Name = "Mine", Body = "x" });
        var vm = await Composer();
        vm.SelectedTemplate = vm.Templates.Single(t => t.Id == "mine");
        Assert.Equal("Delete", vm.DeleteButtonText);
        vm.Confirm = (_, _) => false;
        await vm.DeleteTemplateCommand.ExecuteAsync(null);
        Assert.Empty(_templates.Deleted);
    }

    [Theory]
    [InlineData("", "Hello", "name")]
    [InlineData("N", "", "text")]
    [InlineData("N", "Hello {nam}", "{nam}")]
    public async Task Editor_RefusesWhatTheServerWouldRefuse(string name, string body, string says)
    {
        var editor = new MessageTemplateEditorViewModel(_templates, null) { Name = name, Body = body };
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.Contains(says, editor.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(_templates.Saves);
    }

    [Fact]
    public async Task Editor_UpdatesASavedTemplateById_WithoutAKey()
    {
        var saved = new MessageTemplate { Id = "t1", Key = "offer", Name = "Offer", Body = "Old" };
        var editor = new MessageTemplateEditorViewModel(_templates, saved) { Body = "New text" };
        var closed = false;
        editor.Saved += () => closed = true;
        await editor.SaveCommand.ExecuteAsync(null);

        var (id, request) = Assert.Single(_templates.Saves);
        Assert.Equal("t1", id);
        Assert.Null(request.Key);
        Assert.True(closed);
    }

    // ── Payment reminder ──
    [Fact]
    public async Task Reminder_ShowsTheRealResult_AndIsNotSentTwice()
    {
        _reminders.Answer = () => Task.FromResult(new SendReminderResult { Skipped = true, Status = "cooldown" });
        var vm = await Composer();
        Assert.True(vm.ShowReminder);

        await vm.SendReminderCommand.ExecuteAsync(null);
        Assert.Equal("Reminder for Asha was skipped (cooldown).", vm.StatusText);
        Assert.True(vm.StatusIsProblem);
        Assert.False(vm.SendReminderCommand.CanExecute(null));
        await vm.SendReminderCommand.ExecuteAsync(null);
        Assert.Equal(new[] { "c-Asha" }, _reminders.Sent);
    }

    [Fact]
    public async Task Reminder_FailureCanBeRetried_AndACancelledConfirmSendsNothing()
    {
        _reminders.Answer = () => Task.FromException<SendReminderResult>(new HttpRequestException("Server returned 503."));
        var vm = await Composer();
        await vm.SendReminderCommand.ExecuteAsync(null);
        Assert.Contains("Server returned 503.", vm.StatusText);
        Assert.True(vm.SendReminderCommand.CanExecute(null));

        vm.Confirm = (_, _) => false;
        await vm.SendReminderCommand.ExecuteAsync(null);
        Assert.Single(_reminders.Sent);
    }

    [Fact]
    public async Task Reminder_IsOfferedOnlyForMoneyOwed_WithPermission()
    {
        Assert.False((await Composer(null, Person("Asha", due: 0))).ShowReminder);
        Assert.False((await Composer(new FakePermissions(false, AppModules.Sales))).ShowReminder);
        Assert.False((await Composer(null, new MessageRecipient { Mobile = "9000000001", Due = 10 })).ShowReminder);
    }

    // ── Template service ──
    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler, IHttpClientFactory
    {
        public List<string> Calls { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls.Add($"{request.Method} {request.RequestUri!.AbsolutePath}");
            return Task.FromResult(answer(request));
        }

        public HttpClient CreateClient(string name) => new(this, false) { BaseAddress = new Uri("http://localhost/api/") };
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Service_ReadsTheServersList_AndTellsAnOldServerApart()
    {
        var handler = new Handler(_ => Json(HttpStatusCode.OK,
            """{"success":true,"data":[{"id":null,"key":"offer","name":"Offer","body":"b","isBuiltIn":true}]}"""));
        var list = await new MessageTemplateService(handler).GetAllAsync();
        Assert.False(Assert.Single(list!).IsSaved);

        var old = new Handler(_ => Json(HttpStatusCode.NotFound, """{"success":false,"message":"Route not found"}"""));
        Assert.Null(await new MessageTemplateService(old).GetAllAsync());

        var broken = new Handler(_ => Json(HttpStatusCode.Forbidden, """{"success":false,"message":"Not allowed"}"""));
        var refused = await Assert.ThrowsAnyAsync<HttpRequestException>(() => new MessageTemplateService(broken).GetAllAsync());
        Assert.Equal("Not allowed", refused.Message);
    }

    [Fact]
    public async Task Service_PostsNew_PutsSaved_AndDeletes()
    {
        var handler = new Handler(_ => Json(HttpStatusCode.OK, """{"success":true}"""));
        var service = new MessageTemplateService(handler);
        var request = new SaveMessageTemplateRequest { Name = "n", Body = "b" };

        await service.SaveAsync(null, request);
        await service.SaveAsync("t1", request);
        await service.DeleteAsync("t1");

        Assert.Equal(new[]
        {
            "POST /api/message-templates", "PUT /api/message-templates/t1", "DELETE /api/message-templates/t1",
        }, handler.Calls);
    }

    /// <summary>Head office without the Sales permission.</summary>
    private sealed class CentralWithoutSales : IPermissionService
    {
        public bool IsSuperAdmin => false;
        public bool IsCentralUser => true;
        public bool CanUseWarehouseModule(string module, PermissionAction action) => false;
        public bool Can(string module, PermissionAction action) => false;
        public bool CanCreate(string module) => false;
        public bool CanRead(string module) => false;
        public bool CanUpdate(string module) => false;
        public bool CanDelete(string module) => false;
        public bool CanExport(string module) => false;
        public bool HasModule(string module) => false;
    }
}
