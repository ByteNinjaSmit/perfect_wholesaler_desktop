using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

public partial class ProductViewModel : BaseViewModel
{
    private readonly IProductService _productService;
    private readonly IAuthService _authService;
    private readonly IStoreService _storeService;
    private readonly IPermissionService _permissions;
    private static readonly Random _rng = new();

    // ── Product RBAC (bound to Visibility) ────────────────────────────
    // View-only roles (e.g. Store Manager) may browse items but not create or
    // edit them — the creation/edit form and per-row Edit/Activate buttons hide.
    public bool CanCreateProduct  => _permissions.CanCreate(AppModules.Products);
    public bool CanEditProduct    => _permissions.CanUpdate(AppModules.Products);
    public bool CanManageProducts => CanCreateProduct || CanEditProduct;

    // ── Form fields ───────────────────────────────────────────────────
    [ObservableProperty] private string  _editingId = string.Empty;
    [ObservableProperty] private string  _barcode      = string.Empty;
    [ObservableProperty] private string  _productName  = string.Empty;
    [ObservableProperty] private string  _hsnCode      = string.Empty;
    [ObservableProperty] private string  _unit         = "Pcs";
    [ObservableProperty] private Category? _selectedCategory;
    [ObservableProperty] private decimal _gstPercent   = 0;
    [ObservableProperty] private decimal _mrp;
    [ObservableProperty] private decimal _retailRate;
    [ObservableProperty] private decimal _wholesaleRate;
    [ObservableProperty] private decimal _creditRate;
    [ObservableProperty] private decimal _taxableRate;
    [ObservableProperty] private bool    _isActive     = true;
    [ObservableProperty] private bool    _isEditing;   // true = editing existing product

    // ── List / search / pagination ────────────────────────────────────
    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private int    _currentPage  = 1;
    [ObservableProperty] private int    _totalPages   = 1;
    [ObservableProperty] private int    _totalCount;
    [ObservableProperty] private bool   _hasNextPage;
    [ObservableProperty] private bool   _hasPrevPage;

    private const int PageSize = 30;

    public List<string>  Units    { get; } = new() { "Pcs", "Kg", "Ltr", "Box", "Dozen", "Ctn", "Pair", "Set", "Nos", "Mtr", "Gm" };
    public List<decimal> GstRates { get; } = new() { 0m, 3m, 5m, 12m, 18m, 28m };

    public ObservableCollection<Product>  Products   { get; } = new();
    public ObservableCollection<Category> Categories { get; } = new();

    public ProductViewModel(IProductService productService, IAuthService authService,
        IStoreService storeService, IPermissionService permissions)
    {
        _productService = productService;
        _authService = authService;
        _storeService = storeService;
        _permissions = permissions;
    }

    // ═══════════════════════════════════════════════════════════════════
    // INIT
    // ═══════════════════════════════════════════════════════════════════

    [RelayCommand]
    public async Task InitAsync()
    {
        await LoadCategoriesAsync();
        await LoadProductsAsync();
        GenerateBarcode();
    }

    private async Task LoadCategoriesAsync()
    {
        try
        {
            var categories = await _productService.GetCategoriesAsync();
            Categories.Clear();
            foreach (var c in categories) Categories.Add(c);
        }
        catch (Exception ex) { SetError(ex.Message); }
    }

    [RelayCommand]
    public async Task AddCategoryAsync()
    {
        var dialog = new POS.Client.Views.Common.TextInputDialog(
            "New Category", "Category name:")
        {
            Owner = Application.Current?.MainWindow,
        };
        if (dialog.ShowDialog() != true) return;

        var name = dialog.Value.Trim();
        if (Categories.Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            SetError($"Category '{name}' already exists.");
            return;
        }

        SetBusy(true, "Creating category…");
        try
        {
            var result = await _productService.CreateCategoryAsync(name);
            if (result.Success && result.Data != null)
            {
                Categories.Add(result.Data);
                SelectedCategory = result.Data;
                SetBusy(false, "Category created.");
            }
            else
            {
                SetError(result.Message.Length > 0 ? result.Message : "Category create failed.");
            }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    // ═══════════════════════════════════════════════════════════════════
    // BARCODE
    // ═══════════════════════════════════════════════════════════════════

    [RelayCommand]
    public void GenerateBarcode()
    {
        var used = Products.Select(p => p.Barcode).ToHashSet();
        string code;
        int attempts = 0;
        do
        {
            code = _rng.Next(10000, 100000).ToString();
            attempts++;
        } while (used.Contains(code) && attempts < 500);

        Barcode = code;
    }

    // ═══════════════════════════════════════════════════════════════════
    // SAVE / UPDATE
    // ═══════════════════════════════════════════════════════════════════

    [RelayCommand]
    public async Task SaveProductAsync()
    {
        if (string.IsNullOrWhiteSpace(ProductName))
        {
            MessageBox.Show("Product name is required.", "Validation",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(Barcode))
        {
            MessageBox.Show("Barcode is required. Use Generate or enter manually.", "Validation",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        string? priceError =
            (Mrp < 0 || RetailRate < 0 || WholesaleRate < 0) ? "Prices cannot be negative." :
            (Mrp > 0 && RetailRate > Mrp)                    ? "Retail rate cannot be greater than MRP." :
            (GstPercent < 0 || GstPercent > 100)             ? "GST % must be between 0 and 100." : null;
        if (priceError != null)
        {
            MessageBox.Show(priceError, "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        SetBusy(true, IsEditing ? "Updating product…" : "Saving product…");
        try
        {
            var product = BuildProduct();
            ApiResponse<Product> result;

            if (IsEditing && !string.IsNullOrEmpty(EditingId))
            {
                product.Id = EditingId;
                result = await _productService.UpdateAsync(product);
            }
            else
            {
                result = await _productService.CreateAsync(product);
            }

            if (result.Success)
            {
                SetBusy(false, IsEditing ? "Product updated." : "Product saved.");
                ClearForm();
                await LoadProductsAsync();
            }
            else
            {
                SetError(result.Message.Length > 0 ? result.Message : "Save failed.");
            }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    // ═══════════════════════════════════════════════════════════════════
    // CLEAR FORM
    // ═══════════════════════════════════════════════════════════════════

    [RelayCommand]
    public void ClearForm()
    {
        EditingId     = string.Empty;
        IsEditing     = false;
        ProductName   = string.Empty;
        HsnCode       = string.Empty;
        Unit          = "Pcs";
        SelectedCategory = null;
        GstPercent    = 0;
        Mrp           = 0;
        RetailRate    = 0;
        WholesaleRate = 0;
        CreditRate    = 0;
        TaxableRate   = 0;
        IsActive      = true;
        GenerateBarcode();
        ClearError();
    }

    // ═══════════════════════════════════════════════════════════════════
    // EDIT (load product into form)
    // ═══════════════════════════════════════════════════════════════════

    [RelayCommand]
    public void EditProduct(Product? product)
    {
        if (product == null) return;
        EditingId     = product.Id;
        IsEditing     = true;
        Barcode       = product.Barcode;
        ProductName   = product.Name;
        HsnCode       = product.HsnCode;
        Unit          = product.Unit.Length > 0 ? product.Unit : "Pcs";
        SelectedCategory = Categories.FirstOrDefault(c => c.Id == product.CategoryId);
        GstPercent    = product.GstPercent;
        Mrp           = product.Mrp;
        RetailRate    = product.RetailRate;
        WholesaleRate = product.WholesaleRate;
        CreditRate    = product.CreditRate;
        TaxableRate   = product.TaxableRate;
        IsActive      = product.IsActive;
        SetBusy(false, $"Editing: {product.Name}");
    }

    // ═══════════════════════════════════════════════════════════════════
    // PRINT BARCODE
    // ═══════════════════════════════════════════════════════════════════

    [RelayCommand]
    public void PrintBarcode(Product? product)
    {
        if (product == null) return;
        var printWindow = new POS.Client.Views.Products.BarcodePrintWindow(product, _authService.CurrentUser, _storeService);
        printWindow.ShowDialog();
    }

    // ═══════════════════════════════════════════════════════════════════
    // TOGGLE ACTIVE / INACTIVE
    // ═══════════════════════════════════════════════════════════════════

    [RelayCommand]
    public async Task ToggleActiveAsync(Product? product)
    {
        if (product == null) return;

        string action = product.IsActive ? "Deactivate" : "Activate";
        var confirm = MessageBox.Show(
            $"{action} product '{product.Name}'?",
            $"Confirm {action}",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes) return;

        SetBusy(true, $"{action}ing…");
        try
        {
            var updated = new Product
            {
                Id            = product.Id,
                Name          = product.Name,
                Barcode       = product.Barcode,
                HsnCode       = product.HsnCode,
                Unit          = product.Unit,
                CategoryId    = product.CategoryId,
                GstPercent    = product.GstPercent,
                Mrp           = product.Mrp,
                RetailRate    = product.RetailRate,
                WholesaleRate = product.WholesaleRate,
                CreditRate    = product.CreditRate,
                TaxableRate   = product.TaxableRate,
                IsActive      = !product.IsActive,
            };
            var result = await _productService.UpdateAsync(updated);
            if (result.Success)
            {
                SetBusy(false, $"Product {action.ToLower()}d.");
                await LoadProductsAsync();
                if (IsEditing && EditingId == product.Id) ClearForm();
            }
            else { SetError(result.Message.Length > 0 ? result.Message : $"{action} failed."); }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    // ═══════════════════════════════════════════════════════════════════
    // DELETE (kept for backend compatibility; not exposed in UI)
    // ═══════════════════════════════════════════════════════════════════

    [RelayCommand]
    public async Task DeleteProductAsync(Product? product)
    {
        if (product == null) return;
        var confirm = MessageBox.Show(
            $"Delete product '{product.Name}'?",
            "Confirm Delete",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes) return;

        SetBusy(true, "Deleting…");
        try
        {
            var result = await _productService.DeleteAsync(product.Id);
            if (result.Success)
            {
                SetBusy(false, "Deleted.");
                await LoadProductsAsync();
                if (IsEditing && EditingId == product.Id) ClearForm();
            }
            else { SetError(result.Message.Length > 0 ? result.Message : "Delete failed."); }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    // ═══════════════════════════════════════════════════════════════════
    // SEARCH
    // ═══════════════════════════════════════════════════════════════════

    [RelayCommand]
    public async Task SearchAsync()
    {
        CurrentPage = 1;
        await LoadProductsAsync();
    }

    [RelayCommand]
    public async Task ClearSearchAsync()
    {
        SearchQuery = string.Empty;
        CurrentPage = 1;
        await LoadProductsAsync();
    }

    // ═══════════════════════════════════════════════════════════════════
    // PAGINATION
    // ═══════════════════════════════════════════════════════════════════

    [RelayCommand]
    public async Task NextPageAsync()
    {
        if (!HasNextPage) return;
        CurrentPage++;
        await LoadProductsAsync();
    }

    [RelayCommand]
    public async Task PrevPageAsync()
    {
        if (!HasPrevPage) return;
        CurrentPage--;
        await LoadProductsAsync();
    }

    // ═══════════════════════════════════════════════════════════════════
    // LOAD LIST
    // ═══════════════════════════════════════════════════════════════════

    private async Task LoadProductsAsync()
    {
        SetBusy(true, "Loading…");
        try
        {
            // If search query, use search endpoint; else use paged list
            if (!string.IsNullOrWhiteSpace(SearchQuery))
            {
                var results = await _productService.SearchAsync(SearchQuery.Trim());
                Products.Clear();
                foreach (var p in results) Products.Add(p);
                TotalCount  = results.Count;
                TotalPages  = 1;
                CurrentPage = 1;
                HasNextPage = false;
                HasPrevPage = false;
            }
            else
            {
                var paged = await _productService.GetAllAsync(CurrentPage, PageSize);
                Products.Clear();
                foreach (var p in paged.Items) Products.Add(p);
                TotalCount  = paged.TotalCount;
                TotalPages  = Math.Max(1, paged.TotalPages);
                HasNextPage = CurrentPage < TotalPages;
                HasPrevPage = CurrentPage > 1;
            }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    // ═══════════════════════════════════════════════════════════════════
    // HELPERS
    // ═══════════════════════════════════════════════════════════════════

    private Product BuildProduct() => new()
    {
        Barcode       = Barcode.Trim(),
        Name          = ProductName.Trim(),
        HsnCode       = HsnCode.Trim(),
        CategoryId    = SelectedCategory?.Id ?? string.Empty,
        Unit          = Unit,
        GstPercent    = GstPercent,
        Mrp           = Mrp,
        RetailRate    = RetailRate,
        WholesaleRate = WholesaleRate,
        CreditRate    = CreditRate,
        TaxableRate   = TaxableRate,
        IsActive      = IsActive,
    };
}
