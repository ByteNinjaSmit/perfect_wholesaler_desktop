namespace POS.Client.Models;

public class DashboardStats
{
    public decimal TodaySales { get; set; }
    public decimal TodayPurchase { get; set; }
    public int TotalProducts { get; set; }
    public int LowStockCount { get; set; }
    public decimal TotalReceivable { get; set; }
    public decimal TotalPayable { get; set; }
    public List<StockItem> LowStockItems { get; set; } = new();
    public List<RecentSale> RecentSales { get; set; } = new();
}

public class StockItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Batch { get; set; } = string.Empty;
    public int Stock { get; set; }
    public bool IsNegative => Stock < 0;
}

public class RecentSale
{
    public string BillNo { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalDateTimeConverter))] public DateTime BillDate { get; set; }
    public string BillType { get; set; } = string.Empty;
}
