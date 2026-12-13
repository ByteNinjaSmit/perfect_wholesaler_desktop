using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Common;

/// <summary>One scanned/searched product with the quantity the user typed.</summary>
public partial class ProductLine : ObservableObject
{
    public string ProductId { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Barcode { get; init; } = string.Empty;
    public string Unit { get; init; } = string.Empty;

    [ObservableProperty] private decimal _qty = 1;
}

public partial class ProductQtyLinesControl : UserControl
{
    public static readonly DependencyProperty LinesProperty = DependencyProperty.Register(
        nameof(Lines), typeof(ObservableCollection<ProductLine>), typeof(ProductQtyLinesControl),
        new PropertyMetadata(null));

    public ObservableCollection<ProductLine> Lines
    {
        get => (ObservableCollection<ProductLine>)GetValue(LinesProperty);
        set => SetValue(LinesProperty, value);
    }

    /// <summary>Set by the hosting window before the control is used.</summary>
    public IProductService? ProductService
    {
        get => Search.ProductService;
        set => Search.ProductService = value;
    }

    public ProductQtyLinesControl()
    {
        Lines = new ObservableCollection<ProductLine>();
        InitializeComponent();
        Search.ProductPicked += AddProduct;
    }

    /// <summary>Adds the product, or bumps the quantity when it is already on the sheet.</summary>
    private void AddProduct(Product p)
    {
        var existing = Lines.FirstOrDefault(l => l.ProductId == p.Id);
        if (existing != null) existing.Qty += 1;
        else Lines.Add(new ProductLine { ProductId = p.Id, Name = p.Name, Barcode = p.Barcode, Unit = p.Unit });
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is ProductLine line) Lines.Remove(line);
    }

    /// <summary>Commits an in-progress cell edit so a just-typed quantity is not lost on Save.</summary>
    public void CommitEdits()
    {
        LinesGrid.CommitEdit(DataGridEditingUnit.Row, true);
    }
}
