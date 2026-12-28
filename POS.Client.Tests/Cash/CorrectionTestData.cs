using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Tests.Cash;

internal static class CorrectionTestData
{
    public const string Drawer = "cash1";
    public const string Upi = "upi1";
    public const string Bank = "bank1";

    public static Account Account(string id, string name, string type, decimal balance, string? storeId = "s1") => new()
    {
        Id = id, Name = name, Type = type, CurrentBalance = balance,
        Store = storeId == null ? null : new PopulatedRef { Id = storeId, Name = "Sangamner" },
    };

    public static List<Account> Accounts() => new()
    {
        Account(Bank, "HDFC", "bank", 1000m),
        Account(Upi, "PhonePe", "upi", 500m),
        Account(Drawer, "Cash in Hand", "cash", 26_700m),
    };

    public static CorrectionLeg Leg(string? accountId, decimal amount, string type = "cash") =>
        new() { AccountId = accountId, AccountName = accountId ?? "Not booked", AccountType = type, Amount = amount };

    public static CorrectionGroup Group(string key, params CorrectionLeg[] legs) => new()
    {
        Key = key, Kind = key == "bill" ? "at-bill" : "settlement", Label = key == "bill" ? "Paid with the bill" : "Receipt",
        Amount = legs.Sum(l => l.Amount), Legs = legs.ToList(),
    };

    public static CorrectionBillDetail Detail(
        decimal total = 450m, bool creditEditable = true, int maxLegs = 5, string direction = "in",
        params CorrectionGroup[] groups)
    {
        if (groups.Length == 0) groups = new[] { Group("bill", Leg(Drawer, total)) };
        var paid = groups.Sum(g => g.Amount);
        return new CorrectionBillDetail
        {
            Bill = new CorrectionBill
            {
                Type = "sale", TypeLabel = "Sale", Id = "b1", RefNo = "124", StoreId = "s1", StoreName = "Sangamner",
                Direction = direction, Total = total, Paid = paid, Credit = total - paid,
            },
            Groups = groups.ToList(),
            CreditEditable = creditEditable,
            CreditNote = creditEditable ? "" : "Credit cannot change on a walk-in bill.",
            MaxLegsPerGroup = maxLegs,
            Accounts = Accounts(),
            Version = "v1",
        };
    }

    public static PaymentCorrectionEditor Editor(CorrectionBillDetail? detail = null) => new(detail ?? Detail());

    /// <summary>Key by key, as the user types into a box that starts selected.</summary>
    public static void Type(CorrectionLine line, string text)
    {
        for (var i = 1; i <= text.Length; i++) line.AmountText = text[..i];
    }

    public static void TypeCredit(PaymentCorrectionEditor editor, string text)
    {
        for (var i = 1; i <= text.Length; i++) editor.CreditText = text[..i];
    }
}

internal sealed class FakeCorrectionService : IPaymentCorrectionService
{
    public Func<Task<List<CorrectionType>>> OnTypes { get; set; } =
        () => Task.FromResult(new List<CorrectionType> { new() { Value = "sale", Label = "Sale" }, new() { Value = "sale_return", Label = "Sale Return" } });

    public Func<CorrectionQuery, int, Task<PagedResponse<CorrectionBill>>> OnBills { get; set; } =
        (_, _) => Task.FromResult(new PagedResponse<CorrectionBill> { PageSize = 25 });

    public Func<CorrectionQuery, Task<PagedResponse<CorrectionHistoryRow>>> OnHistory { get; set; } =
        _ => Task.FromResult(new PagedResponse<CorrectionHistoryRow> { PageSize = 25 });

    public Func<CorrectionBillDetail> OnBill { get; set; } = () => CorrectionTestData.Detail();
    public Func<SavePaymentCorrectionRequest, Task> OnSave { get; set; } = _ => Task.CompletedTask;
    public List<SavePaymentCorrectionRequest> Saves { get; } = new();
    public List<CorrectionQuery> BillQueries { get; } = new();
    public int Loads { get; private set; }

    public Task<List<CorrectionType>> GetTypesAsync() => OnTypes();

    public Task<PagedResponse<CorrectionBill>> ListBillsAsync(CorrectionQuery query, int page, int limit)
    {
        BillQueries.Add(query);
        return OnBills(query, page);
    }

    public Task<CorrectionBillDetail> GetBillAsync(string type, string id)
    {
        Loads++;
        return Task.FromResult(OnBill());
    }

    public async Task<CorrectionBillDetail> SaveAsync(string type, string id, SavePaymentCorrectionRequest request)
    {
        Saves.Add(request);
        await OnSave(request);
        return OnBill();
    }

    public Task<PagedResponse<CorrectionHistoryRow>> ListHistoryAsync(CorrectionQuery query, int page, int limit) => OnHistory(query);
}
