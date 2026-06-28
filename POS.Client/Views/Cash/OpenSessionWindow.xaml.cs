using System.Windows;
using POS.Client.DTOs;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Cash;

/// <summary>Open a daily cash session with the counted opening denomination.</summary>
public partial class OpenSessionWindow : Window
{
    private readonly ICashSessionService _sessions;
    private readonly string? _storeId;

    public OpenSessionWindow(ICashSessionService sessions, string? storeId)
    {
        InitializeComponent();
        _sessions = sessions;
        _storeId = storeId;
    }

    private async void Open_Click(object sender, RoutedEventArgs e)
    {
        var req = new OpenSessionRequest
        {
            StoreId = _storeId,
            OpeningDenomination = Denom.GetPayload(),
            Notes = string.IsNullOrWhiteSpace(NotesBox.Text) ? null : NotesBox.Text.Trim(),
        };

        OpenBtn.IsEnabled = false;
        try
        {
            await _sessions.OpenAsync(req);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "Open Session");
            OpenBtn.IsEnabled = true;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
