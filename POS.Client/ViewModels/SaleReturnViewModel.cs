using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

// ── Per-row observable model for the return grid ─────────────────────────────
public partial class SaleReturnItem : ObservableObject
{
    public int     No           { get; set; }
    public string  ProductId    { get; set; } = string.Empty;
    public string  ProductName  { get; set; } = string.Empty;
    public string  Unit         { get; set; } = string.Empty;
    public decimal SoldQty      { get; set; }
    public decimal ReturnedQty  { get; set; }
    public decimal RemainingQty { get; set; }
    public decimal Rate         { get; set; }
    public decimal GstPercent   { get; set; }
    public decimal Mrp          { get; set; }

    [ObservableProperty] private decimal _returnQty;
    [ObservableProperty] private decimal _returnAmount;

    public event Action? Changed;

    partial void OnReturnQtyChanged(decimal value)
    {
        if (value < 0)            { ReturnQty = 0;            return; }
        if (value > RemainingQty) { ReturnQty = RemainingQty; return; }

        decimal taxable = Math.Round(Rate * ReturnQty, 2);
        decimal gst     = Math.Round(taxable * GstPercent / 100m, 2);
        ReturnAmount    = Math.Round(taxable + gst, 2);
        Changed?.Invoke();
    }
}

// ── SaleReturnViewModel ───────────────────────────────────────────────────────
public partial class SaleReturnViewModel : BaseViewModel
{
    private readonly ISalesService _salesService;
    private readonly ICashBankService _cashBankService;

    // ── Search panel ──────────────────────────────────────────────────────────
    [ObservableProperty] private bool   _isSearchPanelVisible = true;
    [ObservableProperty] private string _searchQuery          = string.Empty;
    [ObservableProperty] private bool   _isSearching;
    [ObservableProperty] private string _searchError          = string.Empty;

    public ObservableCollection<SaleForReturn> SearchResults { get; } = new();

    // ── Original sale header ──────────────────────────────────────────────────
    [ObservableProperty] private string  _originalSaleId   = string.Empty;
    [ObservableProperty] private string  _originalBillNo   = string.Empty;
    [ObservableProperty] private string  _originalBillDate = string.Empty;
    [ObservableProperty] private string  _customerName     = string.Empty;
    [ObservableProperty] private string  _customerMobile   = string.Empty;
    [ObservableProperty] private decimal _originalTotal;

    // ── Return config ─────────────────────────────────────────────────────────
    // This quick window is refund-only (no exchange grid) — keep ReturnMode fixed.
    [ObservableProperty] private string   _returnMode        = "refund";
    [ObservableProperty] private string   _reasonCode        = string.Empty;
    [ObservableProperty] private string   _damageDisposition = "restock";
    [ObservableProperty] private string   _reason            = string.Empty;
    [ObservableProperty] private string   _referenceNumber   = string.Empty;
    [ObservableProperty] private DateTime _returnDate        = POS.Client.Helpers.IstDateTime.Instant;

    // ── Settlement ────────────────────────────────────────────────────────────
    [ObservableProperty] private string  _settlementType  = "cash";
    [ObservableProperty] private decimal _settlementAmount;

    // Cash & Bank account the refund routes to (cash/bank settlements only).
    [ObservableProperty] private bool     _isAccountPickerVisible = true;
    [ObservableProperty] private Account? _selectedAccount;
    public ObservableCollection<Account> Accounts { get; } = new();

    // ── Totals ────────────────────────────────────────────────────────────────
    [ObservableProperty] private decimal _totalReturnQty;
    [ObservableProperty] private decimal _totalReturnAmount;

    // ── Items grid ────────────────────────────────────────────────────────────
    public ObservableCollection<SaleReturnItem> ReturnItems { get; } = new();

    // ── Options ───────────────────────────────────────────────────────────────
    public List<string> ReasonCodes        { get; } = ["damaged", "size_issue", "manufacturing_defect", "wrong_product", "other"];
    public List<string> DamageDispositions { get; } = ["restock", "damage_stock", "dead_stock", "supplier_return"];
    public List<string> SettlementTypes    { get; } = ["cash", "bank", "wallet", "adjust_next", "none"];

    // ── Events ────────────────────────────────────────────────────────────────
    public event Action? ReturnSubmitted;

    public SaleReturnViewModel(ISalesService salesService, ICashBankService cashBankService)
    {
        _salesService    = salesService;
        _cashBankService = cashBankService;
    }

    // Damaged / defective goods default to the damage / dead-stock register (not restocked).
    partial void OnReasonCodeChanged(string value)
        => DamageDisposition = value is "damaged" or "manufacturing_defect" ? "damage_stock" : "restock";

    // Account picker only applies to cash/bank refunds. Re-select a matching account.
    partial void OnSettlementTypeChanged(string value)
    {
        IsAccountPickerVisible = value is "cash" or "bank";
        if (IsAccountPickerVisible)
            SelectedAccount = PickDefaultAccount(value);
    }

    // Store of the loaded sale — scopes the deposit-account memory (null = central / unknown).
    private string? _saleStoreId;

    // Prefer an account whose type matches the settlement channel (cash → cash drawer,
    // bank → bank/upi): the one last used for this store + tender (deposit-account
    // memory, scope-checked), else the selector's default; fall back to the first available.
    private Account? PickDefaultAccount(string type)
    {
        if (Accounts.Count == 0) return null;
        bool wantCash = type == "cash";
        var matching = Accounts.Where(a => a.IsCash == wantCash).ToList();
        var (lastCashId, lastBankId) = DepositAccountPreferenceStore.Get(_saleStoreId);
        return DepositAccountSelector.Pick(matching, wantCash ? lastCashId : lastBankId, _saleStoreId)
               ?? Accounts.FirstOrDefault();
    }

    // ── Load Cash & Bank accounts for the refund picker ───────────────────────
    private async Task LoadAccountsAsync()
    {
        try
        {
            var accounts = await _cashBankService.GetAccountsAsync();
            Accounts.Clear();
            foreach (var a in accounts.Where(a => a.IsActive))
                Accounts.Add(a);
            SelectedAccount = PickDefaultAccount(SettlementType);
        }
        catch
        {
            // Non-fatal — server auto-resolves the account when none is sent.
        }
    }

    // ── Search eligible sales ─────────────────────────────────────────────────
    [RelayCommand]
    public async Task SearchAsync()
    {
        SearchError = string.Empty;
        SearchResults.Clear();

        IsSearching = true;
        try
        {
            var results = await _salesService.GetEligibleSalesAsync(SearchQuery.Trim(), limit: 20);
            foreach (var s in results)
                SearchResults.Add(s);

            if (SearchResults.Count == 0)
                SearchError = "No eligible bills found. Bills already fully returned are excluded.";
        }
        catch (Exception ex)
        {
            SearchError = ex.Message;
        }
        finally { IsSearching = false; }
    }

    // ── Select a search result and load it ────────────────────────────────────
    [RelayCommand]
    public async Task SelectSearchResultAsync(SaleForReturn? sale)
    {
        if (sale == null || string.IsNullOrEmpty(sale.Id)) return;
        await LoadSaleAsync(sale.Id);
    }

    // ── Load sale from API ────────────────────────────────────────────────────
    [RelayCommand]
    public async Task LoadSaleAsync(string saleId)
    {
        if (string.IsNullOrEmpty(saleId))
        {
            // No pre-selected bill — show search panel
            IsSearchPanelVisible = true;
            return;
        }

        SetBusy(true, "Loading sale details…");
        try
        {
            var sale = await _salesService.GetSaleForReturnAsync(saleId);
            if (sale == null) { SetError("Sale not found."); return; }
            if (string.Equals(sale.Status, "cancelled", StringComparison.OrdinalIgnoreCase))
            { SetError("This sale has been cancelled and cannot be returned."); return; }

            OriginalSaleId   = sale.Id;
            _saleStoreId     = string.IsNullOrWhiteSpace(sale.StoreId) ? null : sale.StoreId;
            OriginalBillNo   = sale.BillNo;
            OriginalBillDate = sale.BillDate.ToString("dd/MM/yyyy");
            CustomerName     = sale.Customer?.Name   ?? string.Empty;
            CustomerMobile   = sale.Customer?.Mobile ?? string.Empty;
            OriginalTotal    = sale.GrandTotal;

            ReturnItems.Clear();
            int no = 1;
            foreach (var it in sale.Items)
            {
                if (it.RemainingQty <= 0) continue;

                var row = new SaleReturnItem
                {
                    No           = no++,
                    ProductId    = it.ProductInfo?.Id   ?? string.Empty,
                    ProductName  = it.ProductInfo?.Name ?? string.Empty,
                    Unit         = it.ProductInfo?.Unit ?? string.Empty,
                    SoldQty      = it.Qty,
                    ReturnedQty  = it.ReturnedQty,
                    RemainingQty = it.RemainingQty,
                    Rate         = it.Rate,
                    GstPercent   = it.GstPercent,
                    Mrp          = it.Mrp,
                };
                row.Changed += RecalculateTotals;
                ReturnItems.Add(row);
            }

            if (ReturnItems.Count == 0)
            {
                SetError("All items in this bill have already been returned.");
                return;
            }

            await LoadAccountsAsync();

            IsSearchPanelVisible = false;
            SetBusy(false);
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { if (IsBusy) SetBusy(false); }
    }

    // ── Change bill (back to search) ──────────────────────────────────────────
    [RelayCommand]
    public void ChangeBill()
    {
        ReturnItems.Clear();
        OriginalSaleId   = string.Empty;
        OriginalBillNo   = string.Empty;
        CustomerName     = string.Empty;
        TotalReturnQty   = 0;
        TotalReturnAmount = 0;
        SettlementAmount  = 0;
        ClearError();
        IsSearchPanelVisible = true;
    }

    // ── Select / clear all ────────────────────────────────────────────────────
    [RelayCommand]
    public void SelectAll()
    {
        foreach (var item in ReturnItems)
            item.ReturnQty = item.RemainingQty;
        RecalculateTotals();
    }

    [RelayCommand]
    public void ClearAll()
    {
        foreach (var item in ReturnItems)
            item.ReturnQty = 0;
        RecalculateTotals();
    }

    // ── Submit return ─────────────────────────────────────────────────────────
    [RelayCommand]
    public async Task SubmitReturnAsync()
    {
        var returnItems = ReturnItems.Where(i => i.ReturnQty > 0).ToList();
        if (returnItems.Count == 0)
        {
            MessageBox.Show("Enter return quantity for at least one item.",
                "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var confirm = MessageBox.Show(
            $"Submit return of {returnItems.Count} item(s) for Rs. {TotalReturnAmount:N2}?\n" +
            $"Settlement: {SettlementType} — Rs. {SettlementAmount:N2}",
            "Confirm Return", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes) return;

        SetBusy(true, "Submitting return…");
        try
        {
            var request = new CreateSaleReturnRequest
            {
                OriginalSaleId    = OriginalSaleId,
                ReturnMode        = "refund",   // quick window handles refunds only
                ReturnType        = "invoice",
                ReferenceNumber   = string.IsNullOrWhiteSpace(ReferenceNumber) ? null : ReferenceNumber,
                ReturnDate        = ReturnDate.ToString("yyyy-MM-ddTHH:mm:ss"),
                Reason            = string.IsNullOrWhiteSpace(Reason) ? null : Reason,
                ReasonCode        = string.IsNullOrWhiteSpace(ReasonCode) ? null : ReasonCode,
                DamageDisposition = string.IsNullOrWhiteSpace(DamageDisposition) ? null : DamageDisposition,
                Items           = returnItems.Select(i => new SaleReturnItemRequest
                {
                    ProductId = i.ProductId,
                    Qty       = i.ReturnQty,
                }).ToList(),
                Settlement = new SaleReturnSettlementRequest
                {
                    Type       = SettlementType,
                    Direction  = "refund_to_customer",
                    Amount     = SettlementAmount,
                    // Route cash/bank refunds to the chosen account; server auto-resolves when null.
                    AccountId  = SettlementType is "cash" or "bank" ? SelectedAccount?.Id : null,
                    RefundMode = SettlementType is "cash" or "bank"
                        ? (SelectedAccount?.Type ?? SettlementType)
                        : null,
                },
            };

            var result = await _salesService.CreateSaleReturnAsync(request);
            if (result.Success)
            {
                // Remember the refund account for this store + tender (next default).
                if (SettlementType is "cash" or "bank" && SelectedAccount != null)
                    DepositAccountPreferenceStore.Remember(_saleStoreId,
                        SelectedAccount.IsCash ? SelectedAccount.Id : null,
                        SelectedAccount.IsCash ? null : SelectedAccount.Id);
                MessageBox.Show($"Sale return created successfully.\nRefund: Rs. {SettlementAmount:N2}",
                    "Success", MessageBoxButton.OK, MessageBoxImage.Information);
                ReturnSubmitted?.Invoke();
            }
            else
            {
                SetError(result.Message ?? "Return failed.");
            }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    // ── Totals ────────────────────────────────────────────────────────────────
    private void RecalculateTotals()
    {
        TotalReturnQty    = ReturnItems.Sum(i => i.ReturnQty);
        TotalReturnAmount = ReturnItems.Sum(i => i.ReturnAmount);
        SettlementAmount  = TotalReturnAmount;
    }
}
