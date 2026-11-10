using System.Linq;
using System.Windows;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.BranchRequests;

/// <summary>Raise a stock request. Store users are pinned to their store; super admin picks one.</summary>
public partial class BranchRequestWindow : Window
{
    private readonly IBranchRequestService _requests;
    private readonly IStoreService _stores;
    private readonly bool _isSuperAdmin;
    private readonly string? _preStore;

    public BranchRequestWindow(
        IBranchRequestService requests, IProductService products, IStoreService stores,
        bool isSuperAdmin, string? preStore)
    {
        InitializeComponent();
        _requests = requests;
        _stores = stores;
        _isSuperAdmin = isSuperAdmin;
        _preStore = preStore;

        LinesControl.ProductService = products;
        PriorityCombo.ItemsSource = BusinessOpsEnums.RequestPriorityOptions;
        PriorityCombo.SelectedIndex = 0;
        Loaded += async (_, _) => await LoadStoresAsync();
    }

    private async Task LoadStoresAsync()
    {
        try
        {
            var stores = await _stores.GetAllAsync();
            if (!_isSuperAdmin) stores = stores.Where(s => s.Id == _preStore).ToList();
            StoreCombo.ItemsSource = stores;
            StoreCombo.SelectedItem = stores.FirstOrDefault(s => s.Id == _preStore) ?? stores.FirstOrDefault();
            if (!_isSuperAdmin) StoreCombo.IsEnabled = false;
        }
        catch (Exception ex) { DialogService.Error(ex.Message, "New Branch Request"); }
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        LinesControl.CommitEdits();

        if (StoreCombo.SelectedItem is not Store store)
        {
            DialogService.Warning("Choose the store that needs the stock.", "New Branch Request");
            return;
        }
        var lines = LinesControl.Lines.Where(l => l.Qty > 0).ToList();
        if (lines.Count == 0)
        {
            DialogService.Warning("Add at least one product with a quantity above 0.", "New Branch Request");
            return;
        }

        var req = new CreateBranchRequestRequest
        {
            StoreId = store.Id,
            Priority = (PriorityCombo.SelectedItem as BusinessOpsEnums.Option)?.Value ?? "normal",
            Notes = string.IsNullOrWhiteSpace(NotesBox.Text) ? null : NotesBox.Text.Trim(),
            Items = lines.Select(l => new BranchRequestLineRequest { ProductId = l.ProductId, Qty = l.Qty }).ToList(),
        };

        SaveBtn.IsEnabled = false;
        try
        {
            var created = await _requests.CreateAsync(req);
            DialogService.Info($"Request {created?.RefNo} sent to the warehouse.", "New Branch Request");
            DialogResult = true;
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "New Branch Request");
            SaveBtn.IsEnabled = true;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
