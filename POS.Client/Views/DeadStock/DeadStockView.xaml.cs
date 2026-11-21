using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.ViewModels;

namespace POS.Client.Views.DeadStock;

public partial class DeadStockView : UserControl
{
    private readonly DeadStockViewModel _viewModel;

    public DeadStockView(DeadStockViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        // Reader bursts land in the search box (list screen: only a detected scan is redirected).
        POS.Client.Helpers.BarcodeScanCapture.Attach(this, SearchBox, () => !viewModel.IsBusy, burstOnly: true);


        Loaded += async (_, _) => await _viewModel.InitCommand.ExecuteAsync(null);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.Enter && SearchBox.IsKeyboardFocusWithin)
        {
            _viewModel.SearchCommand.Execute(null);
            e.Handled = true;
        }
    }
}
