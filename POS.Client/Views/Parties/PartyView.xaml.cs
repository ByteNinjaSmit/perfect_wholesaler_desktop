using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using System.Windows.Input;
using POS.Client.ViewModels;

namespace POS.Client.Views.Parties;

public partial class PartyView : UserControl
{
    private readonly PartyViewModel _viewModel;

    public PartyView(PartyViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) => await _viewModel.InitCommand.ExecuteAsync(null);
    }

    private void OnOpenPaymentReminders(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.CanSendReminders) return;
        var window = App.ServiceProvider?.GetService<PaymentReminderWindow>();
        if (window == null) return;
        window.Owner = Window.GetWindow(this);
        window.ShowDialog();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.F2)
        {
            _viewModel.SavePartyCommand.Execute(null);
            e.Handled = true;
        }
    }
}
