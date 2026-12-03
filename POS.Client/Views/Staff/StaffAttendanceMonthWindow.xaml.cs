using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using POS.Client.Models;
using POS.Client.ViewModels;

namespace POS.Client.Views.Staff;

/// <summary>
/// Monthly attendance matrix. The day columns (28–31) are generated here from
/// <see cref="StaffAttendanceMonthViewModel.DayHeaders"/>; everything else is bound.
/// </summary>
public partial class StaffAttendanceMonthWindow : Window
{
    private const double StaffColumnWidth = 170;
    private const double DayColumnWidth = 30;
    private const string CellTemplateKey = "AttendanceDayCellTemplate";
    private const string HeaderTextStyleKey = "MatrixDayHeaderText";
    private static readonly Brush SundayHeaderBrush = new SolidColorBrush(Color.FromRgb(0xC6, 0x28, 0x28));

    private readonly StaffAttendanceMonthViewModel _viewModel;

    public StaffAttendanceMonthWindow(StaffAttendanceMonthViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Title = $"Monthly Attendance — {viewModel.StaffTitle}";

        BuildColumns(viewModel.DayHeaders);
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        Closed += (_, _) => viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        Loaded += async (_, _) => await viewModel.InitCommand.ExecuteAsync(null);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(StaffAttendanceMonthViewModel.DayHeaders))
            BuildColumns(_viewModel.DayHeaders);
    }

    /// <summary>Column 0 = staff name (frozen); columns 1..N = one per day with a vertical "dd ddd" header.</summary>
    private void BuildColumns(IReadOnlyList<AttendanceDayHeader> headers)
    {
        MatrixGrid.Columns.Clear();
        MatrixGrid.Columns.Add(new DataGridTextColumn
        {
            Header = "Staff",
            Binding = new Binding(nameof(AttendanceMatrixRow.StaffName)) { Mode = BindingMode.OneWay },
            Width = StaffColumnWidth,
        });

        var cellTemplate = (DataTemplate)FindResource(CellTemplateKey);
        var headerStyle = (Style)FindResource(HeaderTextStyleKey);
        foreach (var h in headers)
        {
            var factory = new FrameworkElementFactory(typeof(ContentPresenter));
            factory.SetBinding(ContentPresenter.ContentProperty,
                new Binding($"{nameof(AttendanceMatrixRow.Cells)}[{h.Index}]") { Mode = BindingMode.OneWay });
            factory.SetValue(ContentPresenter.ContentTemplateProperty, cellTemplate);

            var headerText = new TextBlock { Text = h.Text, Style = headerStyle };
            if (h.IsSunday) headerText.Foreground = SundayHeaderBrush;

            MatrixGrid.Columns.Add(new DataGridTemplateColumn
            {
                Header = headerText,
                CellTemplate = new DataTemplate { VisualTree = factory },
                Width = DayColumnWidth,
            });
        }
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        // Esc closes the window (an open month dropdown takes Esc first).
        if (e.Key == Key.Escape && !MonthCombo.IsDropDownOpen)
        {
            Close();
            e.Handled = true;
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
