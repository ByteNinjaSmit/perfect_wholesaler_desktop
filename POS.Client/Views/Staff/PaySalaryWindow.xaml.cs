using System.Windows;
using POS.Client.ViewModels;

namespace POS.Client.Views.Staff;

public partial class PaySalaryWindow : Window
{
    public PaySalaryWindow(PaySalaryViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.Completed += () => DialogResult = true;
        Loaded += async (_, _) =>
        {
            if (viewModel.ShowMoneyFields) { AmountBox.Focus(); AmountBox.SelectAll(); }
            await viewModel.InitCommand.ExecuteAsync(null);
        };
    }
}
