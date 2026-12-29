using System.Windows;
using System.Windows.Input;
using POS.Client.ViewModels.Reports;

namespace POS.Client.Views.Reports;

/// <summary>Full-size bills and payments of one Credit Statement account. Esc closes.</summary>
public partial class CreditAccountDetailWindow : Window
{
    public CreditAccountDetailWindow(CreditAccountDetailState detail)
    {
        InitializeComponent();
        DataContext = detail;
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
    }
}
