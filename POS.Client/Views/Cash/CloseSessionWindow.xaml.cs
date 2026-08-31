using System.Windows;
using System.Windows.Media;
using POS.Client.DTOs;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Cash;

/// <summary>
/// Close a cash session: shows the system-expected closing cash (from preview)
/// and live-compares it against the counted closing denomination.
/// </summary>
public partial class CloseSessionWindow : Window
{
    private readonly ICashSessionService _sessions;
    private readonly string _sessionId;
    private decimal _expected;

    public CloseSessionWindow(ICashSessionService sessions, string sessionId)
    {
        InitializeComponent();
        _sessions = sessions;
        _sessionId = sessionId;
        Denom.TotalChanged += UpdateDifference;
        Loaded += async (_, _) => await LoadPreviewAsync();
    }

    private async Task LoadPreviewAsync()
    {
        try
        {
            var p = await _sessions.PreviewAsync(_sessionId);
            if (p == null) return;
            _expected = p.ExpectedClosingCash;
            var m = p.Movements;
            OpeningText.Text = $"₹ {(p.Session?.OpeningCash ?? 0):N2}";
            SalesText.Text = $"₹ {(m?.CashSales ?? 0):N2}";
            ReceivedText.Text = $"₹ {((m?.CashReceived ?? 0) + (m?.CashToOnlineIn ?? 0)):N2}";
            OutText.Text = $"₹ {((m?.CashExpenses ?? 0) + (m?.CashGiven ?? 0) + (m?.OnlineToCashIn ?? 0) + (m?.SalaryPaid ?? 0)):N2}";
            ExpectedText.Text = $"₹ {_expected:N2}";

            var acctName = p.LinkedAccount?.Name ?? p.Session?.LinkedAccountName ?? "Cash in Hand";
            AccountLabel.Text = $"{acctName} · book balance";
            BookText.Text = $"₹ {p.BookBalance:N2}";
            UpdateDifference();
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "Close Session");
        }
    }

    private void UpdateDifference()
    {
        var diff = Denom.Total() - _expected;
        DiffText.Text = diff == 0 ? "Tallied ✓" : $"₹ {diff:N2}";
        var brush = diff == 0 ? "#1B7A33" : (diff > 0 ? "#1565C0" : "#C62828");
        DiffText.Foreground = (Brush)new BrushConverter().ConvertFromString(brush)!;
        DiffBorder.Background = (Brush)new BrushConverter().ConvertFromString(diff == 0 ? "#F1F8F2" : "#FFF4F4")!;
    }

    private async void Close_Click(object sender, RoutedEventArgs e)
    {
        var req = new CloseSessionRequest
        {
            ClosingDenomination = Denom.GetPayload(),
            Notes = string.IsNullOrWhiteSpace(NotesBox.Text) ? null : NotesBox.Text.Trim(),
        };

        CloseBtn.IsEnabled = false;
        try
        {
            await _sessions.CloseAsync(_sessionId, req);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "Close Session");
            CloseBtn.IsEnabled = true;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
