using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Models.Labels;
using POS.Client.Services.Interfaces;
using POS.Client.Services.Labels;

namespace POS.Client.ViewModels.Labels;

public sealed partial class LabelDesignerViewModel : ObservableObject
{
    private readonly ILabelTemplateStore _store;
    private readonly IPermissionService _permissions;
    private readonly IProductService? _productService;

    // ── RBAC Permissions ─────────────────────────────────────────────────
    public bool CanManage => _permissions.IsSuperAdmin || _permissions.CanUpdate(AppModules.Products);

    // ── Template List ────────────────────────────────────────────────────
    public ObservableCollection<LabelTemplate> Templates { get; } = new();
    [ObservableProperty] private LabelTemplate? _selectedTemplate;

    // ── Current Template Form Fields ─────────────────────────────────────
    [ObservableProperty] private string _templateName = string.Empty;
    [ObservableProperty] private double _widthMm = 48.0;
    [ObservableProperty] private double _heightMm = 20.0;
    [ObservableProperty] private int _columns = 4;
    [ObservableProperty] private int _rows = 14;
    [ObservableProperty] private double _columnGapMm = 2.0;
    [ObservableProperty] private double _rowGapMm = 1.0;
    [ObservableProperty] private double _marginTopMm = 2.0;
    [ObservableProperty] private double _marginBottomMm = 2.0;
    [ObservableProperty] private double _marginLeftMm = 0.0;
    [ObservableProperty] private double _marginRightMm = 0.0;
    [ObservableProperty] private LabelPaperKind _paperKind = LabelPaperKind.A4;
    [ObservableProperty] private LabelOrientation _orientation = LabelOrientation.Portrait;
    [ObservableProperty] private LabelBorderStyle _borderStyle = LabelBorderStyle.Hairline;
    [ObservableProperty] private bool _isBuiltIn;
    [ObservableProperty] private bool _isDefault;

    public bool IsA4Paper => PaperKind == LabelPaperKind.A4;
    public bool CanEditProperties => !IsBuiltIn && CanManage;

    // ── Elements Collection ──────────────────────────────────────────────
    public ObservableCollection<LabelElementViewModel> Elements { get; } = new();
    [ObservableProperty] private LabelElementViewModel? _selectedElement;

    // ── Preview & Zoom ───────────────────────────────────────────────────
    [ObservableProperty] private double _zoom = 2.0; // 200% default
    [ObservableProperty] private bool _isSheetPreview;
    [ObservableProperty] private FrameworkElement? _previewVisual;

    // ── Sample Product Data ──────────────────────────────────────────────
    [ObservableProperty] private BarcodeLabelItem _sampleItem = new()
    {
        Name = "Basmati Rice 5kg Premium",
        Barcode = "8901030383456",
        PriceText = "₹450.00",
        Mrp = 499.00m,
        RetailRate = 450.00m,
        WholesaleRate = 420.00m,
        Unit = "Bag",
        HsnCode = "10063020",
        GstPercent = 5.0m,
        Sku = "RICE-05K",
        Quantity = 1,
        PackedDate = POS.Client.Helpers.IstDateTime.Today
    };

    // ── Validation Feedback ──────────────────────────────────────────────
    public ObservableCollection<string> ValidationErrors { get; } = new();
    public ObservableCollection<string> ValidationWarnings { get; } = new();
    [ObservableProperty] private bool _hasErrors;
    [ObservableProperty] private bool _hasWarnings;
    [ObservableProperty] private string _validationSummary = string.Empty;

    public event Action? RequestClose;

    public LabelDesignerViewModel(
        ILabelTemplateStore store,
        IPermissionService permissions,
        IProductService? productService = null)
    {
        _store = store;
        _permissions = permissions;
        _productService = productService;

        LoadTemplates();
    }

    public void LoadTemplates()
    {
        Templates.Clear();
        var all = _store.GetAll();
        foreach (var t in all)
        {
            Templates.Add(t);
        }

        var defaultTemplate = _store.GetDefault();
        SelectedTemplate = Templates.FirstOrDefault(t => t.Id == defaultTemplate.Id) ?? Templates.FirstOrDefault();
    }

    partial void OnSelectedTemplateChanged(LabelTemplate? value)
    {
        if (value == null) return;

        TemplateName = value.Name;
        WidthMm = value.WidthMm;
        HeightMm = value.HeightMm;
        Columns = value.Columns;
        Rows = value.Rows;
        ColumnGapMm = value.ColumnGapMm;
        RowGapMm = value.RowGapMm;
        MarginTopMm = value.PageMarginsMm?.Top ?? 2.0;
        MarginBottomMm = value.PageMarginsMm?.Bottom ?? 2.0;
        MarginLeftMm = value.PageMarginsMm?.Left ?? 0.0;
        MarginRightMm = value.PageMarginsMm?.Right ?? 0.0;
        PaperKind = value.PaperKind;
        Orientation = value.Orientation;
        BorderStyle = value.BorderStyle;
        IsBuiltIn = value.IsBuiltIn;
        IsDefault = value.IsDefault;

        Elements.Clear();
        foreach (var el in value.Elements)
        {
            var vm = LabelElementViewModel.FromModel(el);
            vm.PropertyChanged += (_, _) => OnElementPropertyChanged();
            Elements.Add(vm);
        }

        SelectedElement = Elements.FirstOrDefault();
        OnPropertyChanged(nameof(CanEditProperties));
        OnPropertyChanged(nameof(IsA4Paper));

        RefreshPreview();
        Validate();
    }

    partial void OnPaperKindChanged(LabelPaperKind value)
    {
        OnPropertyChanged(nameof(IsA4Paper));
        RefreshPreview();
        Validate();
    }

    partial void OnWidthMmChanged(double value) { RefreshPreview(); Validate(); }
    partial void OnHeightMmChanged(double value) { RefreshPreview(); Validate(); }
    partial void OnColumnsChanged(int value) { RefreshPreview(); Validate(); }
    partial void OnRowsChanged(int value) { RefreshPreview(); Validate(); }
    partial void OnColumnGapMmChanged(double value) { RefreshPreview(); Validate(); }
    partial void OnRowGapMmChanged(double value) { RefreshPreview(); Validate(); }
    partial void OnMarginTopMmChanged(double value) { RefreshPreview(); Validate(); }
    partial void OnMarginBottomMmChanged(double value) { RefreshPreview(); Validate(); }
    partial void OnMarginLeftMmChanged(double value) { RefreshPreview(); Validate(); }
    partial void OnMarginRightMmChanged(double value) { RefreshPreview(); Validate(); }
    partial void OnOrientationChanged(LabelOrientation value) { RefreshPreview(); Validate(); }
    partial void OnBorderStyleChanged(LabelBorderStyle value) { RefreshPreview(); Validate(); }
    partial void OnZoomChanged(double value) { RefreshPreview(); }
    partial void OnIsSheetPreviewChanged(bool value) { RefreshPreview(); }

    private void OnElementPropertyChanged()
    {
        RefreshPreview();
        Validate();
    }

    partial void OnSelectedElementChanged(LabelElementViewModel? value)
    {
        foreach (var el in Elements)
            el.IsSelected = el == value;

        RefreshPreview();
    }

    public LabelTemplate BuildCurrentTemplate()
    {
        return new LabelTemplate
        {
            Id = SelectedTemplate?.Id ?? Guid.NewGuid(),
            Name = TemplateName.Trim(),
            WidthMm = WidthMm,
            HeightMm = HeightMm,
            Columns = Columns,
            Rows = Rows,
            ColumnGapMm = ColumnGapMm,
            RowGapMm = RowGapMm,
            PageMarginsMm = new LabelPageMargins(MarginTopMm, MarginLeftMm, MarginRightMm, MarginBottomMm),
            PaperKind = PaperKind,
            Orientation = Orientation,
            BorderStyle = BorderStyle,
            IsBuiltIn = IsBuiltIn,
            IsDefault = IsDefault,
            Elements = Elements.Select(e => e.ToModel()).ToList()
        };
    }

    public void RefreshPreview()
    {
        var template = BuildCurrentTemplate();
        if (IsSheetPreview && PaperKind == LabelPaperKind.A4)
        {
            PreviewVisual = BuildSheetPreview(template, SampleItem);
        }
        else
        {
            PreviewVisual = LabelRenderer.Build(template, SampleItem, isDesignerPreview: true);
        }
    }

    private static FrameworkElement BuildSheetPreview(LabelTemplate template, BarcodeLabelItem item)
    {
        var layout = SheetLayoutCalculator.Calculate(template);

        // Preview full sheet scaled down to fit on screen
        var sheetBorder = new System.Windows.Controls.Border
        {
            Width = layout.PageWidthPx,
            Height = layout.PageHeightPx,
            Background = System.Windows.Media.Brushes.White,
            BorderBrush = System.Windows.Media.Brushes.DarkGray,
            BorderThickness = new Thickness(1),
            SnapsToDevicePixels = true
        };

        var canvas = new System.Windows.Controls.Canvas
        {
            Width = layout.PageWidthPx,
            Height = layout.PageHeightPx
        };
        sheetBorder.Child = canvas;

        int count = Math.Min(layout.LabelsPerPage, 60); // draw 1 full page
        for (int i = 0; i < count; i++)
        {
            int col = i % layout.Columns;
            int row = i / layout.Columns;

            double left = layout.LeftMarginPx + (col * (layout.LabelWidthPx + layout.ColumnGapPx));
            double top = layout.TopMarginPx + (row * (layout.LabelHeightPx + layout.RowGapPx));

            var sticker = LabelRenderer.Build(template, item);
            System.Windows.Controls.Canvas.SetLeft(sticker, left);
            System.Windows.Controls.Canvas.SetTop(sticker, top);
            canvas.Children.Add(sticker);
        }

        return sheetBorder;
    }

    public void Validate()
    {
        var template = BuildCurrentTemplate();
        var result = LabelTemplateValidator.Validate(template);

        ValidationErrors.Clear();
        foreach (var err in result.Errors)
            ValidationErrors.Add(err);

        ValidationWarnings.Clear();
        foreach (var w in result.Warnings)
            ValidationWarnings.Add(w);

        HasErrors = !result.IsValid;
        HasWarnings = ValidationWarnings.Count > 0;

        if (HasErrors)
        {
            ValidationSummary = $"Cannot save: {ValidationErrors[0]}";
        }
        else if (HasWarnings)
        {
            ValidationSummary = $"Warning: {ValidationWarnings[0]}";
        }
        else
        {
            ValidationSummary = "Template is valid.";
        }
    }

    // ── Template Actions ─────────────────────────────────────────────────

    [RelayCommand]
    private void NewTemplate()
    {
        var newT = new LabelTemplate
        {
            Id = Guid.NewGuid(),
            Name = "New Custom Label",
            WidthMm = 48,
            HeightMm = 20,
            Columns = 4,
            Rows = 14,
            ColumnGapMm = 2,
            RowGapMm = 1,
            PageMarginsMm = new(2.0, 0, 0, 2.0),
            PaperKind = LabelPaperKind.A4,
            BorderStyle = LabelBorderStyle.Hairline,
            IsBuiltIn = false,
            IsDefault = false,
            Elements = BuiltInLabelTemplates.Create48x20().Elements.Select(e => e.Clone()).ToList()
        };

        _store.Save(newT);
        Templates.Add(newT);
        SelectedTemplate = newT;
    }

    [RelayCommand]
    private void DuplicateTemplate()
    {
        if (SelectedTemplate == null) return;

        var copy = SelectedTemplate.Clone(asNewCustom: true);
        copy.Name = $"{SelectedTemplate.Name} (Copy)";

        _store.Save(copy);
        Templates.Add(copy);
        SelectedTemplate = copy;
    }

    [RelayCommand]
    private void RenameTemplate()
    {
        if (SelectedTemplate == null || IsBuiltIn) return;

        var dlg = new Views.Common.TextInputDialog(
            "Rename Template",
            "Enter new template name:",
            TemplateName);

        if (dlg.ShowDialog() == true && !string.IsNullOrWhiteSpace(dlg.Value) && dlg.Value != TemplateName)
        {
            TemplateName = dlg.Value;
            SaveTemplate();
        }
    }

    [RelayCommand]
    private void DeleteTemplate()
    {
        if (SelectedTemplate == null || IsBuiltIn) return;

        var result = MessageBox.Show(
            $"Are you sure you want to delete template '{TemplateName}'?",
            "Delete Template",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result == MessageBoxResult.Yes)
        {
            var id = SelectedTemplate.Id;
            if (_store.Delete(id))
            {
                Templates.Remove(SelectedTemplate);
                SelectedTemplate = Templates.FirstOrDefault();
            }
        }
    }

    [RelayCommand]
    private void SetDefaultTemplate()
    {
        if (SelectedTemplate == null) return;

        IsDefault = true;
        if (!IsBuiltIn)
        {
            SaveTemplate();
        }
        else
        {
            // For built-in, clone to custom or remember default ID
            var custom = SelectedTemplate.Clone(asNewCustom: true);
            custom.Name = $"{SelectedTemplate.Name} (Default)";
            custom.IsDefault = true;
            _store.Save(custom);
            LoadTemplates();
            SelectedTemplate = Templates.FirstOrDefault(t => t.Id == custom.Id);
        }
    }

    [RelayCommand]
    private void SaveTemplate()
    {
        if (!CanManage)
        {
            MessageBox.Show("You do not have permission to modify label templates.", "Permission Denied", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        Validate();
        if (HasErrors)
        {
            MessageBox.Show(string.Join("\n", ValidationErrors), "Validation Errors", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        if (IsBuiltIn)
        {
            // Prompt to Save As a new custom template
            SaveAsTemplate();
            return;
        }

        var template = BuildCurrentTemplate();
        _store.Save(template);

        int idx = Templates.IndexOf(SelectedTemplate!);
        if (idx >= 0)
        {
            Templates[idx] = template;
            SelectedTemplate = template;
        }

        MessageBox.Show("Template saved successfully.", "Label Designer", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    [RelayCommand]
    private void SaveAsTemplate()
    {
        if (!CanManage)
        {
            MessageBox.Show("You do not have permission to create label templates.", "Permission Denied", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var dlg = new Views.Common.TextInputDialog(
            "Save Template As",
            "Enter name for the new template:",
            $"{TemplateName} (Custom)");

        if (dlg.ShowDialog() != true || string.IsNullOrWhiteSpace(dlg.Value)) return;

        var copy = BuildCurrentTemplate().Clone(asNewCustom: true);
        copy.Name = dlg.Value;

        _store.Save(copy);
        Templates.Add(copy);
        SelectedTemplate = copy;

        MessageBox.Show($"Saved as '{copy.Name}'.", "Label Designer", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    [RelayCommand]
    private void ImportTemplate()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Import Label Template",
            Filter = "Label Template (*.json)|*.json|All Files (*.*)|*.*"
        };

        if (dlg.ShowDialog() == true)
        {
            try
            {
                var json = File.ReadAllText(dlg.FileName);
                var imported = _store.ImportFromJson(json);
                _store.Save(imported);
                Templates.Add(imported);
                SelectedTemplate = imported;
                MessageBox.Show($"Imported template '{imported.Name}' successfully.", "Import", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to import template: {ex.Message}", "Import Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    [RelayCommand]
    private void ExportTemplate()
    {
        if (SelectedTemplate == null) return;

        var dlg = new SaveFileDialog
        {
            Title = "Export Label Template",
            Filter = "Label Template (*.json)|*.json",
            FileName = $"{SelectedTemplate.Name.Replace(" ", "_")}.json"
        };

        if (dlg.ShowDialog() == true)
        {
            try
            {
                var json = _store.ExportToJson(BuildCurrentTemplate());
                File.WriteAllText(dlg.FileName, json);
                MessageBox.Show($"Template exported to {dlg.FileName}", "Export", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to export template: {ex.Message}", "Export Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    // ── Element Actions ──────────────────────────────────────────────────

    [RelayCommand]
    private void AddElement(LabelElementKind kind)
    {
        if (IsBuiltIn)
        {
            MessageBox.Show("Built-in templates are read-only. Click 'Duplicate' to customize.", "Notice", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var newEl = new LabelElementViewModel
        {
            Kind = kind,
            Visible = true,
            XMm = 2.0,
            YMm = 2.0,
            WidthMm = Math.Min(30.0, WidthMm - 4.0),
            HeightMm = kind == LabelElementKind.Barcode ? 10.0 : 6.0,
            FontSizePt = 9.0,
            Bold = false,
            Align = LabelAlignment.Left
        };
        newEl.PropertyChanged += (_, _) => OnElementPropertyChanged();

        Elements.Add(newEl);
        SelectedElement = newEl;
        RefreshPreview();
        Validate();
    }

    [RelayCommand]
    private void RemoveElement()
    {
        if (SelectedElement == null || IsBuiltIn) return;

        Elements.Remove(SelectedElement);
        SelectedElement = Elements.LastOrDefault();
        RefreshPreview();
        Validate();
    }

    [RelayCommand]
    private void MoveElementUp()
    {
        if (SelectedElement == null || IsBuiltIn) return;

        int idx = Elements.IndexOf(SelectedElement);
        if (idx > 0)
        {
            Elements.Move(idx, idx - 1);
            RefreshPreview();
        }
    }

    [RelayCommand]
    private void MoveElementDown()
    {
        if (SelectedElement == null || IsBuiltIn) return;

        int idx = Elements.IndexOf(SelectedElement);
        if (idx >= 0 && idx < Elements.Count - 1)
        {
            Elements.Move(idx, idx + 1);
            RefreshPreview();
        }
    }

    // ── Nudge with Arrow Keys ────────────────────────────────────────────

    public void NudgeElement(Key key, bool isShift)
    {
        if (SelectedElement == null || IsBuiltIn) return;

        double step = isShift ? LabelDesignerConstants.NudgeCoarseMm : LabelDesignerConstants.NudgeFineMm;
        double dx = 0, dy = 0;

        switch (key)
        {
            case Key.Left: dx = -step; break;
            case Key.Right: dx = step; break;
            case Key.Up: dy = -step; break;
            case Key.Down: dy = step; break;
            default: return;
        }

        SelectedElement.Nudge(dx, dy, WidthMm, HeightMm);
        RefreshPreview();
        Validate();
    }

    // ── Test Print ───────────────────────────────────────────────────────

    [RelayCommand]
    private void TestPrint()
    {
        var template = BuildCurrentTemplate();
        var item = new BarcodeLabelItem
        {
            Name = SampleItem.Name,
            Barcode = SampleItem.Barcode,
            PriceText = SampleItem.PriceText,
            Mrp = SampleItem.Mrp,
            RetailRate = SampleItem.RetailRate,
            WholesaleRate = SampleItem.WholesaleRate,
            Unit = SampleItem.Unit,
            HsnCode = SampleItem.HsnCode,
            GstPercent = SampleItem.GstPercent,
            Sku = SampleItem.Sku,
            Quantity = 1,
            PackedDate = SampleItem.PackedDate
        };

        BarcodeLabelPrinter.Print(new[] { item }, template, BarcodeLabelPrinter.DefaultBusinessName);
    }

    // ── Product Picker ───────────────────────────────────────────────────

    [RelayCommand]
    private void PickProduct()
    {
        if (_productService == null) return;

        var picker = new Views.Products.ProductPickerWindow(_productService)
        {
            Owner = Application.Current.MainWindow
        };

        if (picker.ShowDialog() == true && picker.SelectedProduct != null)
        {
            var p = picker.SelectedProduct;
            SampleItem = BarcodeLabelItem.FromProduct(p, 1);
            RefreshPreview();
        }
    }

    [RelayCommand]
    private void Close() => RequestClose?.Invoke();
}
