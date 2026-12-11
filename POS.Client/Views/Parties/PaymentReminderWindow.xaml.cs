using System.Windows;
using POS.Client.ViewModels;

namespace POS.Client.Views.Parties;

/// <summary>Modal list of overdue customers with per-row and bulk WhatsApp payment reminders.</summary>
public partial class PaymentReminderWindow : Window
{
    /// <summary>Opens the reminder window as a dialog over the window hosting <paramref name="caller"/>.</summary>
    public static void ShowFor(DependencyObject caller)
    {
        if (App.ServiceProvider?.GetService(typeof(PaymentReminderWindow)) is not PaymentReminderWindow window) return;
        window.Owner = GetWindow(caller);
        window.ShowDialog();
    }

    public PaymentReminderWindow(PaymentReminderViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.LoadCommand.ExecuteAsync(null);
    }
}
