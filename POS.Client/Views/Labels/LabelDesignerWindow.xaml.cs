using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.Constants;
using POS.Client.Models.Labels;
using POS.Client.Services.Interfaces;
using POS.Client.Services.Labels;
using POS.Client.ViewModels.Labels;

namespace POS.Client.Views.Labels;

public partial class LabelDesignerWindow : Window
{
    private readonly LabelDesignerViewModel _vm;
    private bool _isDragging;
    private Point _dragStartPoint;
    private double _initialXMm;
    private double _initialYMm;
    private FrameworkElement? _draggedVisual;

    public LabelDesignerWindow(
        ILabelTemplateStore store,
        IPermissionService permissions,
        IProductService? productService = null)
    {
        InitializeComponent();
        _vm = new LabelDesignerViewModel(store, permissions, productService);
        _vm.RequestClose += Close;
        DataContext = _vm;
    }

    private void RadioSingle_Checked(object sender, RoutedEventArgs e)
    {
        if (_vm != null) _vm.IsSheetPreview = false;
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        // If typing in a TextBox, let typing proceed
        if (Keyboard.FocusedElement is TextBox) return;

        if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down)
        {
            bool isShift = Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift);
            _vm.NudgeElement(e.Key, isShift);
            e.Handled = true;
        }
    }

    // ── Mouse Drag & Select ──────────────────────────────────────────────

    private void PreviewHost_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_vm.IsSheetPreview || _vm.IsBuiltIn) return;

        var hit = VisualTreeHelperHit(e.GetPosition(PreviewHost));
        if (hit?.Tag is LabelElement element)
        {
            var matchVm = _vm.Elements.FirstOrDefault(el => el.Id == element.Id);
            if (matchVm != null)
            {
                _vm.SelectedElement = matchVm;
                _isDragging = true;
                _dragStartPoint = e.GetPosition(this);
                _initialXMm = matchVm.XMm;
                _initialYMm = matchVm.YMm;
                _draggedVisual = hit;
                PreviewHost.CaptureMouse();
                e.Handled = true;
            }
        }
    }

    private void PreviewHost_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDragging || _vm.SelectedElement == null || _draggedVisual == null) return;

        var currentPoint = e.GetPosition(this);
        double deltaXPx = (currentPoint.X - _dragStartPoint.X) / _vm.Zoom;
        double deltaYPx = (currentPoint.Y - _dragStartPoint.Y) / _vm.Zoom;

        double deltaXMm = deltaXPx * LabelDesignerConstants.PxToMm;
        double deltaYMm = deltaYPx * LabelDesignerConstants.PxToMm;

        double targetX = Math.Round((_initialXMm + deltaXMm) / LabelDesignerConstants.GridSnapMm) * LabelDesignerConstants.GridSnapMm;
        double targetY = Math.Round((_initialYMm + deltaYMm) / LabelDesignerConstants.GridSnapMm) * LabelDesignerConstants.GridSnapMm;

        _vm.SelectedElement.XMm = Math.Clamp(targetX, 0, Math.Max(0, _vm.WidthMm - _vm.SelectedElement.WidthMm));
        _vm.SelectedElement.YMm = Math.Clamp(targetY, 0, Math.Max(0, _vm.HeightMm - _vm.SelectedElement.HeightMm));
    }

    private void PreviewHost_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDragging)
        {
            _isDragging = false;
            _draggedVisual = null;
            PreviewHost.ReleaseMouseCapture();
            _vm.RefreshPreview();
            _vm.Validate();
        }
    }

    private FrameworkElement? VisualTreeHelperHit(Point p)
    {
        if (PreviewHost.Content is Border border && border.Child is Canvas canvas)
        {
            foreach (UIElement child in canvas.Children)
            {
                if (child is FrameworkElement fe && fe.Tag is LabelElement)
                {
                    double l = Canvas.GetLeft(fe);
                    double t = Canvas.GetTop(fe);
                    var rect = new Rect(l, t, fe.Width, fe.Height);
                    if (rect.Contains(p)) return fe;
                }
            }
        }
        return null;
    }

    // ── Field Addition Clicks ────────────────────────────────────────────

    private void AddProductName_Click(object sender, RoutedEventArgs e) => _vm.AddElementCommand.Execute(LabelElementKind.ProductName);
    private void AddBarcode_Click(object sender, RoutedEventArgs e) => _vm.AddElementCommand.Execute(LabelElementKind.Barcode);
    private void AddBarcodeText_Click(object sender, RoutedEventArgs e) => _vm.AddElementCommand.Execute(LabelElementKind.BarcodeText);
    private void AddBusinessName_Click(object sender, RoutedEventArgs e) => _vm.AddElementCommand.Execute(LabelElementKind.BusinessName);
    private void AddStoreName_Click(object sender, RoutedEventArgs e) => _vm.AddElementCommand.Execute(LabelElementKind.StoreName);
    private void AddRetailRate_Click(object sender, RoutedEventArgs e) => _vm.AddElementCommand.Execute(LabelElementKind.RetailRate);
    private void AddMrp_Click(object sender, RoutedEventArgs e) => _vm.AddElementCommand.Execute(LabelElementKind.Mrp);
    private void AddWholesaleRate_Click(object sender, RoutedEventArgs e) => _vm.AddElementCommand.Execute(LabelElementKind.WholesaleRate);
    private void AddUnit_Click(object sender, RoutedEventArgs e) => _vm.AddElementCommand.Execute(LabelElementKind.Unit);
    private void AddHsn_Click(object sender, RoutedEventArgs e) => _vm.AddElementCommand.Execute(LabelElementKind.HsnCode);
    private void AddGst_Click(object sender, RoutedEventArgs e) => _vm.AddElementCommand.Execute(LabelElementKind.GstPercent);
    private void AddSku_Click(object sender, RoutedEventArgs e) => _vm.AddElementCommand.Execute(LabelElementKind.Sku);
    private void AddCustomText_Click(object sender, RoutedEventArgs e) => _vm.AddElementCommand.Execute(LabelElementKind.CustomText);
    private void AddPackedDate_Click(object sender, RoutedEventArgs e) => _vm.AddElementCommand.Execute(LabelElementKind.PackedDate);
}
