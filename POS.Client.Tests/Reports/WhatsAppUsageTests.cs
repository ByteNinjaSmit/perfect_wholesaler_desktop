using System.Text.Json;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using Xunit;

namespace POS.Client.Tests.Reports;

public class WhatsAppUsageTests
{
    private static ReportQuery Query() => new()
    {
        From = new DateTime(2026, 12, 1),
        To = new DateTime(2026, 12, 3),
        Scope = ReportScopes.Store,
        StoreId = "64b000000000000000000001",
        Page = 2,
        PageSize = 25,
    };

    [Fact]
    public void SummaryUrl_CarriesOnlyTheSharedFilters()
    {
        var url = WhatsAppUsageQuery.SummaryUrl(Query());
        Assert.Equal(
            "whatsapp/usage/summary?dateFrom=2026-12-01&dateTo=2026-12-03&scope=store&storeId=64b000000000000000000001",
            url);
    }

    [Fact]
    public void MessagesUrl_AddsListFilters_DropsBlanks_AndTrimsSearch()
    {
        var url = WhatsAppUsageQuery.MessagesUrl(Query(), new WhatsAppMessageFilter
        {
            Type = WhatsAppUsageConstants.TypePaymentReminder,
            Status = "",
            Search = "  98765 ",
        });
        Assert.StartsWith("whatsapp/usage/messages?", url);
        Assert.Contains("type=payment_reminder", url);
        Assert.Contains("search=98765", url);
        Assert.Contains("page=2", url);
        Assert.Contains("limit=25", url);
        Assert.DoesNotContain("status=", url);
    }

    [Fact]
    public void MessagesUrl_ClampsPageSizeToServerMaximum()
    {
        var q = Query();
        q.PageSize = 5000;
        var url = WhatsAppUsageQuery.MessagesUrl(q, new WhatsAppMessageFilter());
        Assert.Contains($"limit={WhatsAppUsageConstants.MaxMessagesPageSize}", url);
    }

    [Fact]
    public void Bars_AreOldestFirst_ScaledToBusiestDay_AndKeepSmallDaysVisible()
    {
        var days = new List<WhatsAppDailyRow>
        {
            new() { Date = "2026-12-03", Sent = 1, Total = 1 },
            new() { Date = "2026-12-01", Sent = 80, Failed = 10, Skipped = 10, Total = 100 },
            new() { Date = "2026-12-02", Total = 0 },
        };

        var bars = WhatsAppUsageBars.Build(days, maxHeight: 50, minHeight: 2);

        Assert.Equal(new[] { "2026-12-01", "2026-12-02", "2026-12-03" }, bars.Select(b => b.Date));
        Assert.Equal(40, bars[0].SentHeight, 3);   // 80 / 100 × 50
        Assert.Equal(10, bars[0].OtherHeight, 3);  // 20 / 100 × 50
        Assert.Equal(0, bars[1].SentHeight);
        Assert.Equal(2, bars[2].SentHeight);       // 1 / 100 × 50 = 0.5 → min height
    }

    [Fact]
    public void Bars_EmptyInput_GivesNoBars()
    {
        Assert.Empty(WhatsAppUsageBars.Build(Array.Empty<WhatsAppDailyRow>()));
    }

    [Fact]
    public void Summary_DeserializesTheServerShape_AndTotalRowMirrorsTotals()
    {
        const string json = """
        {
          "success": true,
          "data": {
            "scope": "company",
            "totals": { "sent": 13, "pending": 1, "failed": 3, "skipped": 4, "total": 21, "cost": 1.495, "attempted": 17 },
            "daily": [
              { "date": "2026-12-01", "sent": 3, "pending": 0, "failed": 2, "skipped": 0, "total": 5, "cost": 0.345 },
              { "date": "2026-12-02", "sent": 10, "pending": 1, "failed": 1, "skipped": 4, "total": 16, "cost": 1.15 }
            ],
            "byTemplate": [
              { "type": "sale_receipt", "title": "Sale Receipt", "templateName": "pw_sales_receipt", "category": "UTILITY",
                "ratePerMessageInr": 0.115, "sent": 10, "pending": 1, "failed": 1, "skipped": 4, "total": 16, "cost": 1.15 }
            ],
            "templates": [ { "key": "sale-receipt", "messageType": "sale_receipt", "title": "Sale Receipt" } ]
          }
        }
        """;

        var resp = JsonSerializer.Deserialize<ApiResponse<WhatsAppUsageSummary>>(json)!;
        var s = resp.Data!;

        Assert.Equal(2, s.Daily.Count);
        Assert.Equal(s.Totals.Sent, s.Daily.Sum(d => d.Sent));
        Assert.Equal(s.Totals.Cost, s.Daily.Sum(d => d.Cost));
        Assert.Equal(76.5, s.Totals.SendSuccessPercent);
        Assert.Equal("sale_receipt", s.Templates[0].MessageType);
        Assert.Equal("01/12/2026 Tue", s.Daily[0].DayLabel);

        var total = WhatsAppDailyRow.TotalOf(s.Totals, "TOTAL");
        Assert.True(total.IsTotalRow);
        Assert.Equal("TOTAL", total.DayLabel);
        Assert.Equal(21, total.Total);
    }

    [Fact]
    public void MessageRow_ParsesTime_StatusLabel_AndReasonDetail()
    {
        const string json = """
        { "success": true, "message": "Success",
          "data": [
            { "id": "1", "at": "2026-12-02T06:02:00.000Z", "type": "sale_receipt", "title": "Sale Receipt",
              "status": "failed", "reason": "(#131026) undeliverable", "error": "(#131026) undeliverable", "cost": 0 },
            { "id": "2", "at": "", "type": "payment_reminder", "status": "skipped",
              "reason": "No valid mobile number", "error": "no-mobile", "cost": 0 }
          ],
          "pagination": { "page": 1, "limit": 50, "total": 2, "totalPages": 1, "hasNext": false, "hasPrev": false } }
        """;

        var resp = JsonSerializer.Deserialize<PaginatedApiResponse<WhatsAppMessageRow>>(json)!;
        var failed = resp.Data[0];
        var skipped = resp.Data[1];

        Assert.Equal(new DateTimeOffset(2026, 12, 2, 6, 2, 0, TimeSpan.Zero).LocalDateTime, failed.AtLocal);
        Assert.Equal("Failed", failed.StatusLabel);
        Assert.Equal("(#131026) undeliverable", failed.ReasonDetail);

        Assert.Null(skipped.AtLocal);
        Assert.Equal("Skipped", skipped.StatusLabel);
        Assert.Equal("No valid mobile number\n(no-mobile)", skipped.ReasonDetail);
        Assert.Equal(2, resp.Pagination.Total);
    }
}
