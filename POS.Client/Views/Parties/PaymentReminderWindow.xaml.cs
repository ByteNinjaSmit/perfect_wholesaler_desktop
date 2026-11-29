using System.Windows;
using POS.Client.ViewModels;

namespace POS.Client.Views.Parties;

/// <summary>Modal list of overdue customers with per-row and bulk WhatsApp payment reminders.</summary>
public partial class PaymentReminderWindow : Window
{
    public PaymentReminderWindow(PaymentReminderViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.LoadCommand.ExecuteAsync(null);
    }
}
