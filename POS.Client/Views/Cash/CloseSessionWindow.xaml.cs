using System.Windows;
using System.Windows.Media;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Sessions;

namespace POS.Client.Views.Cash;

/// <summary>
/// Close a cash session: shows the system-expected closing cash (from preview)
/// and live-compares it against the counted closing denomination. The session
/// can be closed only when the two tally.
/// </summary>
public partial class CloseSessionWindow : Window
{
    private const string DialogTitle = "Close Session";

    private readonly ICashSessionService _sessions;
    private readonly ICashBankService _cashBank;
    private readonly IPermissionService _permissions;
    private readonly ITabularExportService _exporter;
    private readonly string _sessionId;
    private readonly string? _storeName;
    private decimal _expected;
    private bool _previewLoaded;
    private bool _closing;
    private string? _linkedAccountId;

    public CloseSessionWindow(ICashSessionService sessions, ICashBankService cashBank,
        IPermissionService permissions, ITabularExportService exporter, string sessionId, string? storeName = null)
    {
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;   // keep the buttons on screen at 125% scaling
        _sessions = sessions;
        _cashBank = cashBank;
        _permissions = permissions;
        _exporter = exporter;
        _sessionId = sessionId;
        _storeName = storeName;
        CanAdjust = permissions.CanUpdate(AppModules.CashBank);
        Denom.TotalChanged += UpdateDifference;
        UpdateDifference();
        Loaded += async (_, _) => await LoadPreviewAsync();
    }

    private bool CanAdjust { get; }

    private async Task LoadPreviewAsync()
    {
        _previewLoaded = false;
        UpdateDifference();
        try
        {
            var p = await _sessions.PreviewAsync(_sessionId);
            if (p == null) return;
            _expected = p.ExpectedClosingCash;
            var m = p.Movements;
            OpeningText.Text = SessionMoney.Full(p.Session?.OpeningCash);
            SalesText.Text = SessionMoney.Full(m?.CashSales);
            ReceivedText.Text = SessionMoney.Full(m?.CashReceived + m?.CashToOnlineIn);
            OutText.Text = SessionMoney.Full(m?.TotalOut);
            ExpectedText.Text = SessionMoney.Full(_expected);

            var acctName = p.LinkedAccount?.Name ?? p.Session?.LinkedAccountName ?? "Cash in Hand";
            AccountLabel.Text = $"{acctName} · book balance";
            BookText.Text = SessionMoney.Full(p.BookBalance);

            _linkedAccountId = p.LinkedAccount?.Id;
            AdjustBtn.Visibility = CanAdjust && !string.IsNullOrEmpty(_linkedAccountId)
                ? Visibility.Visible
                : Visibility.Collapsed;
            _previewLoaded = true;
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, DialogTitle);
        }
        UpdateDifference();
    }

    private bool IsTallied => _previewLoaded && CashTally.IsTallied(Denom.Total(), _expected);

    private void UpdateDifference()
    {
        var diff = Denom.Total() - _expected;
        var tallied = IsTallied;
        DiffText.Text = _previewLoaded ? CashTally.Describe(diff) : "—";
        var brush = tallied ? "#1B7A33" : (diff > 0 ? "#1565C0" : "#C62828");
        DiffText.Foreground = (Brush)new BrushConverter().ConvertFromString(brush)!;
        DiffBorder.Background = (Brush)new BrushConverter().ConvertFromString(tallied ? "#F1F8F2" : "#FFF4F4")!;
        TallyHint.Text = !_previewLoaded
            ? "Waiting for the expected cash. Use Refresh expected if it does not load."
            : tallied ? CashEnums.SessionTalliedHint : CashEnums.SessionNotTalliedHint;
        CloseBtn.IsEnabled = tallied && !_closing;
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await LoadPreviewAsync();

    // Lets a short or extra drawer be explained; what was counted here stays.
    private async void MoneyFlow_Click(object sender, RoutedEventArgs e)
    {
        var detail = new SessionDetailViewModel(_sessions, _permissions, _exporter, _sessionId, _storeName);
        new SessionDetailWindow(detail) { Owner = this }.ShowDialog();
        await LoadPreviewAsync();
    }

    private async void Adjust_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var account = (await _cashBank.GetAccountsAsync()).FirstOrDefault(a => a.Id == _linkedAccountId);
            if (account == null)
            {
                DialogService.Warning("The linked cash account is not available. Adjust it from Cash & Bank.", DialogTitle);
                return;
            }
            new AdjustMoneyWindow(_cashBank, account) { Owner = this }.ShowDialog();
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, DialogTitle);
            return;
        }
        await LoadPreviewAsync();
    }

    private async void Close_Click(object sender, RoutedEventArgs e)
    {
        _closing = true;
        CloseBtn.IsEnabled = false;
        try
        {
            // A sale or payment may have posted since the window opened.
            await LoadPreviewAsync();
            if (!IsTallied)
            {
                DialogService.Warning(CashEnums.SessionNotTalliedHint, DialogTitle);
                return;
            }

            await _sessions.CloseAsync(_sessionId, new CloseSessionRequest
            {
                ClosingDenomination = Denom.GetPayload(),
                Notes = string.IsNullOrWhiteSpace(NotesBox.Text) ? null : NotesBox.Text.Trim(),
            });
            DialogResult = true;
        }
        catch (ApiException ex) when (ex.Code == CashEnums.SessionNotTalliedCode)
        {
            if (ex.DetailNumber("expected") is { } expected)
            {
                _expected = expected;
                ExpectedText.Text = SessionMoney.Full(_expected);
            }
            DialogService.Warning(ex.Message, DialogTitle);
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, DialogTitle);
        }
        finally
        {
            _closing = false;
            UpdateDifference();
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
