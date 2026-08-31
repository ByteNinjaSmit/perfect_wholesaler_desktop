using System.Windows;
using System.Windows.Media;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Cash;

/// <summary>
/// Read-only view of a cash session: opening (and, if closed, closing) denomination
/// counts plus the day's cash movements and tally difference.
/// </summary>
public partial class SessionDetailWindow : Window
{
    private readonly ICashSessionService _sessions;
    private readonly string _sessionId;

    public SessionDetailWindow(ICashSessionService sessions, string sessionId)
    {
        InitializeComponent();
        _sessions = sessions;
        _sessionId = sessionId;
        OpeningDenom.SetReadOnly(true);
        ClosingDenom.SetReadOnly(true);
        Loaded += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            var s = await _sessions.GetByIdAsync(_sessionId);
            if (s == null) return;

            HeaderText.Text = $"{s.StoreName}  •  {s.SessionDateDisplay}  •  {s.StatusLabel}";
            SubText.Text = s.IsOpen
                ? $"Opened {s.OpenedAtDisplay} by {s.OpenedByName}"
                : $"Opened {s.OpenedAtDisplay} by {s.OpenedByName}   |   Closed {s.ClosedAtDisplay} by {s.ClosedByName}";
            AccountText.Text = $"Reconciled with: {s.LinkedAccountName}";

            OpeningDenom.SetValues(s.OpeningDenomination);

            // For an OPEN session the stored summary is still zero — pull the live
            // day movements + expected cash from the preview endpoint instead.
            CashSessionSummary? m = s.Summary;
            decimal expected = s.ExpectedClosingCash;
            decimal? bookBalance = s.LinkedAccount?.CurrentBalance;

            if (s.IsOpen)
            {
                ClosingHeader.Text = "Closing Count (session still open)";
                try
                {
                    var p = await _sessions.PreviewAsync(_sessionId);
                    if (p != null)
                    {
                        m = p.Movements;
                        expected = p.ExpectedClosingCash;
                        bookBalance = p.BookBalance;
                        if (p.LinkedAccount != null)
                            AccountText.Text = $"Reconciled with: {p.LinkedAccount.Name}";
                    }
                }
                catch { /* fall back to stored (zero) summary */ }
            }
            else
            {
                ClosingDenom.SetValues(s.ClosingDenomination);
            }

            SalesText.Text = $"₹ {(m?.CashSales ?? 0):N2}";
            ReceivedText.Text = $"₹ {((m?.CashReceived ?? 0) + (m?.CashToOnlineIn ?? 0)):N2}";
            OutText.Text = $"₹ {((m?.CashExpenses ?? 0) + (m?.CashGiven ?? 0) + (m?.OnlineToCashIn ?? 0) + (m?.SalaryPaid ?? 0)):N2}";
            ExpectedText.Text = $"₹ {expected:N2}";
            BookText.Text = bookBalance.HasValue ? $"₹ {bookBalance.Value:N2}" : "—";

            if (s.IsOpen)
            {
                DiffText.Text = "—";
                DiffText.Foreground = (Brush)new BrushConverter().ConvertFromString("#555")!;
            }
            else
            {
                DiffText.Text = s.DifferenceLabel;
                DiffText.Foreground = (Brush)new BrushConverter().ConvertFromString(s.DifferenceColor)!;
            }
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "Cash Session Detail");
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
