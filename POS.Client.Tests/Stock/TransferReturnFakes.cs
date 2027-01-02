using System.Reflection;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Billing;
using POS.Client.Tests.Reports;
using POS.Client.ViewModels;

namespace POS.Client.Tests.Stock;

/// <summary>Stand-ins and sample data for "Return to warehouse".</summary>
internal sealed class FakeTransfers : ITransferService
{
    public List<TransferListItem> Rows { get; } = new();
    public List<(string Id, string Reason)> Returns { get; } = new();
    public Exception? ReturnFailure { get; set; }
    /// <summary>When set, the return stays in flight until the test completes it.</summary>
    public TaskCompletionSource? PendingReturn { get; set; }
    public int HistoryLoads { get; private set; }

    public Task ReturnTransferAsync(string id, string reason)
    {
        Returns.Add((id, reason));
        if (ReturnFailure != null) return Task.FromException(ReturnFailure);
        return PendingReturn?.Task ?? Task.CompletedTask;
    }

    public Task<PagedResponse<TransferListItem>> GetTransfersAsync(string? status = null, string? search = null, int page = 1, int limit = 30)
    {
        HistoryLoads++;
        return Task.FromResult(new PagedResponse<TransferListItem>
        {
            Items = Rows.ToList(), TotalCount = Rows.Count, Page = page, PageSize = limit,
        });
    }

    public Task<Warehouse?> GetWarehouseAsync() =>
        Task.FromResult<Warehouse?>(new Warehouse { Id = "wh1", Name = TransferSamples.Warehouse });

    public Task<TransferDetail?> GetTransferByIdAsync(string id) => throw new NotSupportedException();
    public Task<TransferCreateResult> CreateTransferAsync(CreateTransferRequest request) => throw new NotSupportedException();
    public Task DispatchTransferAsync(string id) => throw new NotSupportedException();
    public Task CompleteTransferAsync(string id) => throw new NotSupportedException();
    public Task CancelTransferAsync(string id) => throw new NotSupportedException();
}

/// <summary>Warehouse stock list only; every other member is never called.</summary>
public class WarehouseStockStub : DispatchProxy
{
    public List<InventoryItem> Items { get; } = new();
    public int Searches { get; private set; }

    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        if (method!.Name != nameof(IInventoryService.GetInventoryAsync)) throw new NotSupportedException(method.Name);
        Searches++;
        return Task.FromResult(new PagedResponse<InventoryItem> { Items = Items.ToList(), TotalCount = Items.Count });
    }

    public static (IInventoryService Service, WarehouseStockStub Stub) Create()
    {
        var service = DispatchProxy.Create<IInventoryService, WarehouseStockStub>();
        return (service, (WarehouseStockStub)(object)service);
    }
}

internal static class TransferSamples
{
    public const string Warehouse = "Central Warehouse";
    public const string Store = "PERFECT WHOLESALER SANGAMNER";

    public static TransferListItem Row(string id, int number, string status, decimal qty = 5) => new()
    {
        Id = id, TransferNo = number, Status = status, TotalQty = qty, TotalAmount = 88613.50m,
        Store = new NamedRef { Id = "st1", Name = Store },
        Warehouse = new NamedRef { Id = "wh1", Name = Warehouse },
        CreatedAt = new DateTime(2026, 12, 30, 17, 45, 0, DateTimeKind.Local),
    };

    public static TransferDetail Detail(string status) => new()
    {
        Id = "t5", TransferNo = 5, Status = status, TotalQty = 64, TotalAmount = 16000,
        Notes = "Winter stock for the branch",
        Store = new NamedRef { Id = "st1", Name = Store },
        Warehouse = new NamedRef { Id = "wh1", Name = Warehouse },
        CreatedBy = new UserRef { Id = "u1", Name = "Head Office Admin" },
        CreatedAt = new DateTime(2026, 12, 30, 17, 45, 0, DateTimeKind.Local),
        Items = new()
        {
            new TransferDetailItem
            {
                Product = new TransferProductRef { Id = "p1", Name = "U.S LYCRA SHIRT", Barcode = "8901234567890", Unit = "pcs" },
                Qty = 64, PurchaseRate = 250, Mrp = 599, RetailRate = 450, WholesaleRate = 320, GstPercent = 5,
            },
        },
    };

    public static PermissionService Permissions(string role, string? storeId, bool update = true) =>
        new(new FakeAuth(new UserInfo
        {
            Role = role,
            StoreId = storeId,
            Permissions = new() { new ModulePermission { Module = AppModules.Transfers, Create = true, Read = true, Update = update } },
        }));

    public static TransferStockViewModel ViewModel(
        FakeTransfers transfers, IPermissionService permissions, IInventoryService? inventory = null) =>
        new(transfers, inventory ?? WarehouseStockStub.Create().Service, null!,
            new FakeStoreService { OnGetAll = _ => Task.FromResult(new List<Store> { new() { Id = "st1", Name = Store } }) },
            permissions, new NoopExporter());
}
