using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Win32;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Common;

/// <summary>
/// Generic export picker — module-agnostic. The report screen supplies the
/// module key/label + its current filter set (via ReportListViewModel.ExportRequested);
/// this dialog fetches the role-scoped field catalog, lets the user pick a
/// subset + CSV/Excel format, then streams the file and prompts a save location.
/// One dialog serves every exportable module — no per-module UI duplication.
/// </summary>
public partial class ExportDialog : Window
{
    private readonly IExportService _exportService;
    private readonly string _module;
    private readonly Dictionary<string, string?> _filters;
    private readonly string? _financialYearId;
    private bool _exporting;

    public ObservableCollection<CheckableExportField> Fields { get; } = new();

    public ExportDialog(
        IExportService exportService,
        string module,
        string moduleLabel,
        Dictionary<string, string?> filters,
        string? financialYearId)
    {
        InitializeComponent();
        _exportService = exportService;
        _module = module;
        _filters = filters;
        _financialYearId = financialYearId;

        ModuleNameText.Text = $"{moduleLabel} — Export";
        FieldsList.ItemsSource = Fields;

        Loaded += async (_, _) => await LoadFieldsAsync();
    }

    private async Task LoadFieldsAsync()
    {
        ExportButton.IsEnabled = false;
        try
        {
            var fields = await _exportService.GetFieldsAsync(_module);
            Fields.Clear();
            foreach (var f in fields)
                Fields.Add(new CheckableExportField(f.Key, f.Label) { IsChecked = true });

            if (Fields.Count == 0)
                ShowStatus("No exportable fields available for this module.");
        }
        catch (Exception ex)
        {
            ShowStatus($"Failed to load fields: {ex.Message}");
        }
        finally
        {
            ExportButton.IsEnabled = true;
        }
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var f in Fields) f.IsChecked = true;
    }

    private void SelectNone_Click(object sender, RoutedEventArgs e)
    {
        foreach (var f in Fields) f.IsChecked = false;
    }

    private async void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        if (_exporting) return;

        var selectedKeys = Fields.Where(f => f.IsChecked).Select(f => f.Key).ToList();
        if (selectedKeys.Count == 0)
        {
            ShowStatus("Select at least one field.");
            return;
        }

        _exporting = true;
        ExportButton.IsEnabled = false;
        ExportButton.Content = "Exporting…";
        HideStatus();
        try
        {
            var format = ExcelRadio.IsChecked == true ? "xlsx" : "csv";
            var result = await _exportService.ExportAsync(_module, selectedKeys, _filters, format, _financialYearId);
            if (!result.Success || result.Bytes == null)
            {
                ShowStatus(string.IsNullOrWhiteSpace(result.Message) ? "Export failed." : result.Message);
                return;
            }

            var dlg = new SaveFileDialog
            {
                FileName = string.IsNullOrWhiteSpace(result.FileName) ? $"{_module}-export.{format}" : result.FileName,
                Filter = format == "xlsx" ? "Excel Workbook (*.xlsx)|*.xlsx" : "CSV File (*.csv)|*.csv",
                DefaultExt = format,
            };
            if (dlg.ShowDialog() != true) return;

            await File.WriteAllBytesAsync(dlg.FileName, result.Bytes);
            DialogService.Info($"Exported {selectedKeys.Count} field(s) to:\n{dlg.FileName}", "Export Complete");
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            ShowStatus($"Export failed: {ex.Message}");
        }
        finally
        {
            _exporting = false;
            ExportButton.IsEnabled = true;
            ExportButton.Content = "Export";
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => Close();

    private void ShowStatus(string message)
    {
        StatusText.Text = message;
        StatusText.Visibility = Visibility.Visible;
    }

    private void HideStatus() => StatusText.Visibility = Visibility.Collapsed;
}

/// <summary>One field row in the export picker — presentation-only, not a server model.</summary>
public partial class CheckableExportField : ObservableObject
{
    public string Key { get; }
    public string Label { get; }

    [ObservableProperty] private bool _isChecked;

    public CheckableExportField(string key, string label)
    {
        Key = key;
        Label = label;
    }
}
